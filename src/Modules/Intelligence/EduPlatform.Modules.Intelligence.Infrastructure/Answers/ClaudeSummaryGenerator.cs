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

        var client = new AnthropicClient { ApiKey = settings.ApiKey };

        var response = await client.Messages.Create(new MessageCreateParams
        {
            Model = settings.Model,
            MaxTokens = settings.MaxTokens,
            System = new List<TextBlockParam>
            {
                new() { Text = SystemPrompt, CacheControl = new CacheControlEphemeral() },
            },
            Messages =
            [
                new UserMessageParam
                {
                    Content = $"Материал: {title}\n\n{string.Join("\n\n", sections)}",
                },
            ],
        }, cancellationToken).ConfigureAwait(false);

        if (response.StopReason == "refusal")
        {
            return SummaryResult.Failure("refusal");
        }

        if (response.StopReason == "max_tokens")
        {
            return SummaryResult.Failure("max-tokens");
        }

        var text = string.Join(
            "\n",
            response.Content.Select(block => block.Value).OfType<TextBlock>().Select(block => block.Text));

        return string.IsNullOrWhiteSpace(text)
            ? SummaryResult.Failure("empty")
            : SummaryResult.Success(text.Trim());
    }
}
