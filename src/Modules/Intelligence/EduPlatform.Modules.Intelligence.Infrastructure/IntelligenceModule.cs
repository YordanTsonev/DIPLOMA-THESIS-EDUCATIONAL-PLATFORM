using EduPlatform.BuildingBlocks.Application;
using EduPlatform.BuildingBlocks.Infrastructure.Persistence;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Application.UseCases;
using EduPlatform.Modules.Intelligence.Infrastructure.Answers;
using EduPlatform.Modules.Intelligence.Infrastructure.Embeddings;
using EduPlatform.Modules.Intelligence.Infrastructure.Extraction;
using EduPlatform.Modules.Intelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Pgvector.Npgsql;

namespace EduPlatform.Modules.Intelligence.Infrastructure;

public static class IntelligenceModule
{
    public static IServiceCollection AddIntelligenceModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        dataSourceBuilder.UseVector();
        var dataSource = dataSourceBuilder.Build();

        services.AddSingleton(dataSource);

        services.AddDbContext<IntelligenceDbContext>((provider, options) => options
            .UseNpgsql(dataSource, npgsql => npgsql
                .UseVector()
                .MigrationsHistoryTable("__migrations", IntelligenceDbContext.SchemaName))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(provider.GetRequiredService<PublishDomainEventsInterceptor>()));

        services.AddOptions<EmbeddingOptions>()
            .Bind(configuration.GetSection(EmbeddingOptions.SectionName));

        services.AddHttpClient<IEmbeddingClient, EmbeddingClient>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<EmbeddingOptions>>().Value;
            client.BaseAddress = new Uri(options.Endpoint);
            client.Timeout = TimeSpan.FromMinutes(2);
        });

        services.AddOptions<AnthropicOptions>()
            .Bind(configuration.GetSection(AnthropicOptions.SectionName));

        services.AddSingleton(
            configuration.GetSection(AiQuotaOptions.SectionName).Get<AiQuotaOptions>() ?? new AiQuotaOptions());

        services.AddHandlersFromAssembly(typeof(Chunker).Assembly);
        services.AddScoped<ISummaryGenerator, ClaudeSummaryGenerator>();
        services.AddScoped<IIntelligenceRepository, IntelligenceRepository>();
        services.AddScoped<IChunkSearch, ChunkSearch>();
        services.AddScoped<ITextExtractor, PdfTextExtractor>();
        services.AddScoped<ITextExtractor, WordTextExtractor>();
        services.AddScoped<ITextExtractor, PlainTextExtractor>();

        return services;
    }
}
