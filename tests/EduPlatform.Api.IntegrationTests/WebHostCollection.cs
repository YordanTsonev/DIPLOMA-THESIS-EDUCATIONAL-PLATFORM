namespace EduPlatform.Api.IntegrationTests;

/// <summary>
/// Test classes that stand the whole application up share this collection, so only one of them
/// builds a host at a time. Running them side by side made whichever lost the race fail with
/// "the entry point exited without ever building an IHost".
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WebHostCollection
{
    public const string Name = "web-host";
}
