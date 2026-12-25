using System.Net.Http.Json;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using EduPlatform.Modules.Intelligence.Domain;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Embeddings;

public sealed class EmbeddingOptions
{
    public const string SectionName = "Embeddings";

    public string Endpoint { get; set; } = "http://localhost:8080";

    public int BatchSize { get; set; } = 16;
}

internal sealed class EmbeddingClient(HttpClient http) : IEmbeddingClient
{
    public async Task<IReadOnlyList<float[]>> EmbedAsync(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        if (inputs.Count == 0)
        {
            return [];
        }

        var response = await http
            .PostAsJsonAsync("/embed", new { inputs, truncate = true }, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        var vectors = await response.Content
            .ReadFromJsonAsync<float[][]>(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The embedding service returned no vectors.");

        if (vectors.Length != inputs.Count)
        {
            throw new InvalidOperationException(
                $"Expected {inputs.Count} vectors but received {vectors.Length}.");
        }

        foreach (var vector in vectors)
        {
            if (vector.Length != MaterialChunk.Dimensions)
            {
                throw new InvalidOperationException(
                    $"Expected {MaterialChunk.Dimensions} dimensions but received {vector.Length}.");
            }
        }

        return vectors;
    }
}
