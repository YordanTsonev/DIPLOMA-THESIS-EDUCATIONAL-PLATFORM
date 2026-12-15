using System.Text;
using EduPlatform.Modules.Intelligence.Application.Abstractions;

namespace EduPlatform.Modules.Intelligence.Application.UseCases;

public sealed record TextChunk(int Index, string Content, int? PageNumber);

public static class Chunker
{
    public const int TargetSize = 1200;
    public const int Overlap = 150;

    public static IReadOnlyList<TextChunk> Split(IReadOnlyList<ExtractedPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        var chunks = new List<TextChunk>();

        foreach (var page in pages)
        {
            foreach (var piece in SplitPage(page.Text))
            {
                chunks.Add(new TextChunk(chunks.Count, piece, page.Number));
            }
        }

        return chunks;
    }

    private static IEnumerable<string> SplitPage(string text)
    {
        var paragraphs = text
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var builder = new StringBuilder();

        foreach (var paragraph in paragraphs)
        {
            if (builder.Length > 0 && builder.Length + paragraph.Length + 1 > TargetSize)
            {
                var piece = builder.ToString();
                yield return piece;

                builder.Clear();
                builder.Append(Tail(piece));
            }

            if (paragraph.Length > TargetSize)
            {
                foreach (var slice in Slice(paragraph))
                {
                    if (builder.Length > 0)
                    {
                        yield return builder.ToString();
                        builder.Clear();
                    }

                    yield return slice;
                }

                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(paragraph);
        }

        if (builder.Length > 0)
        {
            yield return builder.ToString();
        }
    }

    private static IEnumerable<string> Slice(string paragraph)
    {
        for (var start = 0; start < paragraph.Length; start += TargetSize)
        {
            yield return paragraph.Substring(start, Math.Min(TargetSize, paragraph.Length - start));
        }
    }

    private static string Tail(string piece)
    {
        if (piece.Length <= Overlap)
        {
            return piece;
        }

        var tail = piece[^Overlap..];
        var boundary = tail.IndexOf(' ', StringComparison.Ordinal);

        return boundary < 0 ? tail : tail[(boundary + 1)..];
    }
}
