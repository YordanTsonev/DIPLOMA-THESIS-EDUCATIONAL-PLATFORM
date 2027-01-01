using Anthropic;
using Anthropic.Models.Messages;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Answers;

internal sealed class ClaudeSummaryGenerator(IOptions<AnthropicOptions> options) : ISummaryGenerator
{
    private const string SystemPrompt =
        """
        Ти си учебен помощник в електронен дневник на българско училище.

        Получаваш текста на един учебен материал и правиш обобщение за ученик,
        който се готви по него. Пиши само на български, по следната подредба:

        ## За какво е
        Две-три изречения какво покрива материалът.

        ## Основното
        Най-важните точки, всяка на отделен ред. Кратко и по същество.

        ## Важни понятия
        Термините от материала с кратко обяснение на всеки.

        ## За контролно
        Какво си заслужава да се запомни.

        Ползвай само каквото пише в материала. Не добавяй знания отвън.
        Ако някой раздел няма какво да съдържа, пропусни го.
        """;

    private const string CombinePrompt =
        """
        Ти си учебен помощник в електронен дневник на българско училище.

        Получаваш обобщенията на последователните части на един учебен материал
        и ги сливаш в едно обобщение за ученик. Пиши само на български,
        по следната подредба:

        ## За какво е
        Две-три изречения какво покрива материалът.

        ## Основното
        Най-важните точки, всяка на отделен ред. Кратко и по същество.

        ## Важни понятия
        Термините от материала с кратко обяснение на всеки.

        ## За контролно
        Какво си заслужава да се запомни.

        Обедини повторенията. Ползвай само каквото пише в частите.
        Ако някой раздел няма какво да съдържа, пропусни го.
        """;

    public Task<SummaryResult> CombineAsync(
        string title,
        IReadOnlyList<string> parts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parts);

        return parts.Count == 0
            ? Task.FromResult(SummaryResult.Failure("no-text"))
            : AskAsync(
                CombinePrompt,
                $"Материал: {title}\n\n{string.Join("\n\n---\n\n", parts)}",
                cancellationToken);
    }

    public async Task<SummaryResult> SummariseAsync(
        string title,
        IReadOnlyList<string> sections,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sections);

        var settings = options.Value;

        if (!settings.IsConfigured)
        {
            throw new InvalidOperationException("The Anthropic API key is not configured.");
        }

        if (sections.Count == 0)
        {
            return SummaryResult.Failure("no-text");
        }

        return await AskAsync(
            SystemPrompt,
            $"Материал: {title}\n\n{string.Join("\n\n", sections)}",
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<SummaryResult> AskAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.IsConfigured)
        {
            throw new InvalidOperationException("The Anthropic API key is not configured.");
        }

        var client = new AnthropicClient { ApiKey = settings.ApiKey };

        var response = await client.Messages.Create(new MessageCreateParams
        {
            Model = settings.Model,
            MaxTokens = settings.MaxTokens,
            System = new List<TextBlockParam>
            {
                new() { Text = systemPrompt, CacheControl = new CacheControlEphemeral() },
            },
            Messages = [new UserMessageParam { Content = userMessage }],
        }, cancellationToken).ConfigureAwait(false);

        var inputTokens = (int)response.Usage.InputTokens;
        var outputTokens = (int)response.Usage.OutputTokens;

        if (response.StopReason == "refusal")
        {
            return SummaryResult.Failure("refusal", inputTokens, outputTokens);
        }

        if (response.StopReason == "max_tokens")
        {
            return SummaryResult.Failure("max-tokens", inputTokens, outputTokens);
        }

        var text = string.Join(
            "\n",
            response.Content.Select(block => block.Value).OfType<TextBlock>().Select(block => block.Text));

        return string.IsNullOrWhiteSpace(text)
            ? SummaryResult.Failure("empty", inputTokens, outputTokens)
            : SummaryResult.Success(text.Trim(), inputTokens, outputTokens);
    }
}
