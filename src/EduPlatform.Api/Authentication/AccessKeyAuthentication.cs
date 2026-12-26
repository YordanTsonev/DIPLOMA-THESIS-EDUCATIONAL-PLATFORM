using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EduPlatform.Modules.Identity.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EduPlatform.Api.Authentication;

internal static class AccessKeyDefaults
{
    public const string Scheme = "AccessKey";

    public const string HeaderName = "X-Api-Key";

    public const string Prefix = "ep_";
}

internal sealed class AccessKeyOptions : AuthenticationSchemeOptions;

internal sealed class AccessKeyAuthenticationHandler(
    IOptionsMonitor<AccessKeyOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IUserRepository users,
    ITokenHasher tokenHasher) : AuthenticationHandler<AccessKeyOptions>(options, logger, encoder)
{
    private static readonly TimeSpan UsageWriteInterval = TimeSpan.FromMinutes(5);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (ReadKey() is not { } presented)
        {
            return AuthenticateResult.NoResult();
        }

        var key = await users
            .FindAccessKeyByHashAsync(tokenHasher.Hash(presented), Context.RequestAborted)
            .ConfigureAwait(false);

        var now = DateTimeOffset.UtcNow;

        if (key is null || !key.IsUsable(now))
        {
            return AuthenticateResult.Fail("The access key is unknown, revoked or expired.");
        }

        var user = await users.FindByIdAsync(key.UserId, Context.RequestAborted).ConfigureAwait(false);

        if (user is null || !user.IsActive)
        {
            return AuthenticateResult.Fail("The owner of this access key can no longer sign in.");
        }

        if (key.LastUsedAt is not { } last || now - last > UsageWriteInterval)
        {
            key.MarkUsed(now);
            await users.SaveChangesAsync(Context.RequestAborted).ConfigureAwait(false);
        }

        var identity = new ClaimsIdentity(
        [
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email.Value),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim("name", user.Name.Full),
            new Claim("role_id", ((int)user.Role).ToString(CultureInfo.InvariantCulture)),
        ],
        AccessKeyDefaults.Scheme);

        return AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), AccessKeyDefaults.Scheme));
    }

    private string? ReadKey()
    {
        if (Request.Headers.TryGetValue(AccessKeyDefaults.HeaderName, out var header)
            && header.ToString() is { Length: > 0 } fromHeader)
        {
            return fromHeader;
        }

        var authorization = Request.Headers.Authorization.ToString();

        return authorization.StartsWith("Bearer " + AccessKeyDefaults.Prefix, StringComparison.Ordinal)
            ? authorization["Bearer ".Length..]
            : null;
    }
}
