using Anthropic;
using Anthropic.Models.Messages;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Answers;

public sealed class AnthropicOptions
{
    public const string SectionName = "Anthropic";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "claude-opus-5-5";

    public int MaxTokens { get; set; } = 4000;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}

internal sealed class ClaudeAnswerGenerator(IOptions<AnthropicOptions> options) : IAnswerGenerator
{
    private const string SystemPrompt =
        """
        Ти си учебен асистент в електронен дневник на българско училище.

        Отговаряй само въз основа на подадените откъси от учебните материали.
        Ако откъсите не съдържат отговора, кажи точно това и предложи на ученика
        към кой учител или материал да се обърне. Не измисляй факти.

        Пиши на български, кратко и ясно, на езика на ученика.
        Когато ползваш откъс, посочи номера му в скоби, например [2].
        """;

    public async Task<string> AnswerAsync(
        string question,
        IReadOnlyList<AnswerContext> context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var settings = options.Value;

        if (!settings.IsConfigured)
        {
            throw new InvalidOperationException("The Anthropic API key is not configured.");
        }

        if (context.Count == 0)
        {
            return "В материалите по твоите предмети няма нищо по този въпрос.";
        }

        var client = new AnthropicClient { ApiKey = settings.ApiKey };

        var excerpts = string.Join(
            "\n\n",
            context.Select((item, index) =>
                $"[{index + 1}] {item.MaterialTitle}"
                + (item.PageNumber is { } page ? $", стр. {page}" : string.Empty)
                + $"\n{item.Content}"));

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
                    Content = $"Откъси от учебните материали:\n\n{excerpts}\n\nВъпрос: {question}",
                },
            ],
        }, cancellationToken).ConfigureAwait(false);

        if (response.StopReason == "refusal")
        {
            return "Не мога да отговоря на този въпрос.";
        }

        var text = string.Join(
            "\n",
            response.Content.Select(block => block.Value).OfType<TextBlock>().Select(block => block.Text));

        return string.IsNullOrWhiteSpace(text)
            ? "Не успях да формулирам отговор по тези материали."
            : text.Trim();
    }
}
