using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using EduPlatform.Modules.Identity.Application.Abstractions;
using EduPlatform.Modules.Identity.Domain;
using Shouldly;

namespace EduPlatform.Api.IntegrationTests;

/// <summary>
/// Guards the only door into the MCP server. An assistant reaches the platform through
/// <c>/mcp</c> with a long lived access key, so these drive the real pipeline — routing,
/// the authentication scheme, the authorisation policy — against a repository that answers
/// from memory, which keeps the tests free of a database without weakening what they prove.
/// </summary>
[Collection(WebHostCollection.Name)]
public sealed class McpEndpointTests(McpFactory factory) : IClassFixture<McpFactory>
{
    private const string Secret = "ep_" + "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task A_request_without_a_key_is_refused()
    {
        using var client = factory.With(FakeUserRepository.Empty());

        var response = await client.SendAsync(Handshake(null));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_key_nobody_issued_is_refused()
    {
        using var client = factory.With(FakeUserRepository.Empty());

        var response = await client.SendAsync(Handshake(Secret));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_bearer_token_that_is_not_an_access_key_is_refused()
    {
        using var client = factory.With(FakeUserRepository.Empty());

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-an-access-key");
        Accept(request);
        request.Content = Body();

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_revoked_key_is_refused()
    {
        var (user, key) = Owner();
        key.Revoke();

        using var client = factory.With(new FakeUserRepository(user, key));

        var response = await client.SendAsync(Handshake(Secret));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_expired_key_is_refused()
    {
        var user = NewUser();
        var expired = AccessKey.Issue(
            user.Id, "вчерашен", Hash(Secret), DateTimeOffset.UtcNow.AddDays(-1));

        using var client = factory.With(new FakeUserRepository(user, expired));

        var response = await client.SendAsync(Handshake(Secret));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_key_whose_owner_was_deactivated_is_refused()
    {
        var (user, key) = Owner();
        user.Deactivate();

        using var client = factory.With(new FakeUserRepository(user, key));

        var response = await client.SendAsync(Handshake(Secret));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_usable_key_opens_the_session_and_is_marked_as_used()
    {
        var (user, key) = Owner();
        var repository = new FakeUserRepository(user, key);

        using var client = factory.With(repository);

        var response = await client.SendAsync(Handshake(Secret));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("\"protocolVersion\"");
        body.ShouldContain("serverInfo");
        body.ShouldContain("tools");

        key.LastUsedAt.ShouldNotBeNull();
        repository.Saved.ShouldBeTrue();
    }

    /// <summary>
    /// The transport runs with sessions, so the handshake hands back an identifier the client
    /// quotes on every later call. Without one the server would answer each request on its own
    /// and refuse the event stream a client opens for messages the server starts.
    /// </summary>
    [Fact]
    public async Task The_handshake_opens_a_session()
    {
        var (user, key) = Owner();

        using var client = factory.With(new FakeUserRepository(user, key));

        var response = await client.SendAsync(Handshake(Secret));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.TryGetValues("Mcp-Session-Id", out var session).ShouldBeTrue();
        session.ShouldNotBeNull();
        session.First().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task The_same_key_is_accepted_in_the_authorization_header()
    {
        var (user, key) = Owner();

        using var client = factory.With(new FakeUserRepository(user, key));

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Secret);
        Accept(request);
        request.Content = Body();

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static HttpRequestMessage Handshake(string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/mcp", UriKind.Relative));

        if (key is not null)
        {
            request.Headers.Add("X-Api-Key", key);
        }

        Accept(request);
        request.Content = Body();
        return request;
    }

    private static void Accept(HttpRequestMessage request)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
    }

    private static StringContent Body()
    {
        var content = new StringContent(
            """
            {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"tests","version":"1.0"}}}
            """,
            Encoding.UTF8,
            "application/json");

        return content;
    }

    private static (User User, AccessKey Key) Owner()
    {
        var user = NewUser();
        var key = AccessKey.Issue(user.Id, "асистент", Hash(Secret), DateTimeOffset.UtcNow.AddDays(365));

        return (user, key);
    }

    private static User NewUser() => User.Register(
        Email.Create("ivan@example.com"),
        PersonName.Create("Иван", "Петров", "Георгиев"),
        "hashed-password",
        UserRole.Student);

    private static string Hash(string secret) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(secret)));
}
