using System.Text;
using DocumentFormat.OpenXml.Packaging;
using EduPlatform.Modules.Intelligence.Application.Abstractions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace EduPlatform.Modules.Intelligence.Infrastructure.Extraction;

internal sealed class PdfTextExtractor : ITextExtractor
{
    public bool Supports(string fileName, string contentType) =>
        fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
        || string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<ExtractedPage>> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

        using var document = PdfDocument.Open(buffer.ToArray());
        var pages = new List<ExtractedPage>();

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var text = ContentOrderTextExtractor.GetText(page);

            if (!string.IsNullOrWhiteSpace(text))
            {
                pages.Add(new ExtractedPage(page.Number, text));
            }
        }

        return pages;
    }
}

internal sealed class WordTextExtractor : ITextExtractor
{
    public bool Supports(string fileName, string contentType) =>
        fileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<ExtractedPage>> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        buffer.Position = 0;

        using var document = WordprocessingDocument.Open(buffer, false);
        var body = document.MainDocumentPart?.Document.Body;

        if (body is null)
        {
            return [];
        }

        var builder = new StringBuilder();

        foreach (var paragraph in body.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>())
        {
            var line = paragraph.InnerText;

            if (!string.IsNullOrWhiteSpace(line))
            {
                builder.AppendLine(line);
            }
        }

        var text = builder.ToString();

        return string.IsNullOrWhiteSpace(text) ? [] : [new ExtractedPage(1, text)];
    }
}

internal sealed class PlainTextExtractor : ITextExtractor
{
    private static readonly string[] Extensions = [".txt", ".md", ".csv"];

    public bool Supports(string fileName, string contentType) =>
        Extensions.Any(extension => fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        || contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<ExtractedPage>> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var reader = new StreamReader(content, Encoding.UTF8, leaveOpen: true);
        var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(text) ? [] : [new ExtractedPage(1, text)];
    }
}
