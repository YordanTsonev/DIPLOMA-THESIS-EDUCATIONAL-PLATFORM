using EduPlatform.Modules.Identity.Application.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EduPlatform.Api.IntegrationTests;

/// <summary>
/// Hosts the application once for the whole test class and lets each test decide what the
/// user repository answers. Building a host per test is what the MCP tests did first, and
/// under the parallel runner that intermittently failed before the host was ever built.
/// </summary>
public sealed class McpFactory : WebApplicationFactory<Program>
{
    private IUserRepository repository = FakeUserRepository.Empty();

    public HttpClient With(IUserRepository answers)
    {
        repository = answers;
        return CreateClient();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IUserRepository>();
            services.AddScoped(_ => repository);
        });
}
