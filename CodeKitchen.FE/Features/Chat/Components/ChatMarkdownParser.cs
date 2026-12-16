using System.Globalization;
using System.Text;

namespace CodeKitchen.FE.Features.Chat.Components;

public enum ChatMarkdownBlockKind
{
    Paragraph,
    Heading,
    Code,
    Quote,
    UnorderedListItem,
    OrderedListItem,
    Divider
}

public enum ChatMarkdownRunStyle
{
    Plain,
    Strong,
    Emphasis,
    Code,
    Link
}

public sealed record ChatMarkdownRun(string Text, ChatMarkdownRunStyle Style, string? LinkTarget = null);

public sealed record ChatMarkdownBlock(
    ChatMarkdownBlockKind Kind,
    IReadOnlyList<ChatMarkdownRun> Runs,
    int Level,
    int Number = 0,
    string? CodeText = null,
    string? CodeLanguage = null);

public static class ChatMarkdownParser
{
    private static readonly (string Delimiter, ChatMarkdownRunStyle Style)[] Delimiters =
    [
        ("**", ChatMarkdownRunStyle.Strong),
        ("__", ChatMarkdownRunStyle.Strong),
        ("`", ChatMarkdownRunStyle.Code),
        ("*", ChatMarkdownRunStyle.Emphasis),
        ("_", ChatMarkdownRunStyle.Emphasis)
    ];

    public static IReadOnlyList<ChatMarkdownBlock> Parse(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
        {
            return [];
        }

        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        var blocks = new List<ChatMarkdownBlock>();
        for (var index = 0; index < lines.Length;)
        {
            var line = lines[index];
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                index++;
                continue;
            }

            if (TryReadFence(trimmed, out var fenceLength, out var language))
            {
                index++;
                var code = new List<string>();
                while (index < lines.Length
                       && !IsClosingFence(lines[index].TrimStart(), fenceLength))
                {
                    code.Add(lines[index++]);
                }

                if (index < lines.Length)
                {
                    index++;
                }

                blocks.Add(new ChatMarkdownBlock(
                    ChatMarkdownBlockKind.Code,
                    [],
                    0,
                    CodeText: string.Join("\n", code),
                    CodeLanguage: language));
                continue;
            }

            if (TryReadHeading(trimmed, out var level, out var heading))
            {
                blocks.Add(new ChatMarkdownBlock(
                    ChatMarkdownBlockKind.Heading,
                    ParseInline(heading),
                    level));
                index++;
                continue;
            }

            if (IsDivider(trimmed))
            {
                blocks.Add(new ChatMarkdownBlock(ChatMarkdownBlockKind.Divider, [], 0));
                index++;
                continue;
            }

            if (TryReadQuote(line, out var quote))
            {
                var quoteLines = new List<string> { quote };
                index++;
                while (index < lines.Length && TryReadQuote(lines[index], out quote))
                {
                    quoteLines.Add(quote);
                    index++;
                }

                blocks.Add(new ChatMarkdownBlock(
                    ChatMarkdownBlockKind.Quote,
                    ParseInline(string.Join('\n', quoteLines)),
                    0));
                continue;
            }

            if (TryReadListItem(line.TrimEnd(), out var listKind, out var listLevel, out var listNumber, out var itemText))
            {
                var kind = listKind;
                var currentLevel = listLevel;
                var currentNumber = listNumber;
                while (true)
                {
                    blocks.Add(new ChatMarkdownBlock(kind, ParseInline(itemText), currentLevel, currentNumber));
                    index++;
                    if (index >= lines.Length
                        || !TryReadListItem(
                            lines[index].TrimEnd(),
                            out var nextKind,
                            out currentLevel,
                            out currentNumber,
                            out itemText)
                        || nextKind != kind)
                    {
                        break;
                    }
                }

                continue;
            }

            var paragraph = new List<string> { trimmed };
            index++;
            while (index < lines.Length
                   && lines[index].Trim().Length > 0
                   && !StartsBlock(lines[index].Trim()))
            {
                paragraph.Add(lines[index].Trim());
                index++;
            }

            blocks.Add(new ChatMarkdownBlock(
                ChatMarkdownBlockKind.Paragraph,
                ParseInline(string.Join(' ', paragraph)),
                0));
        }

        return blocks;
    }

    public static IReadOnlyList<ChatMarkdownRun> ParseInline(string text)
    {
        var runs = new List<ChatMarkdownRun>();
        var plain = new StringBuilder();
        for (var index = 0; index < text.Length;)
        {
            if (text[index] == '\\'
                && index + 1 < text.Length
                && IsEscapable(text[index + 1]))
            {
                plain.Append(text[index + 1]);
                index += 2;
                continue;
            }

            if (text[index] == '['
                && TryReadLink(text, index, out var label, out var target, out var linkEnd))
            {
                FlushPlain(runs, plain);
                runs.Add(new ChatMarkdownRun(label, ChatMarkdownRunStyle.Link, target));
                index = linkEnd;
                continue;
            }

            if (TryReadDelimited(text, index, out var style, out var content, out var end))
            {
                FlushPlain(runs, plain);
                runs.Add(new ChatMarkdownRun(content, style));
                index = end;
                continue;
            }

            plain.Append(text[index++]);
        }

        FlushPlain(runs, plain);
        return runs;
    }

    private static bool StartsBlock(string line) =>
        TryReadFence(line, out _, out _)
        || TryReadHeading(line, out _, out _)
        || IsDivider(line)
        || TryReadQuote(line, out _)
        || TryReadListItem(line, out _, out _, out _, out _);

    private static bool TryReadFence(string line, out int fenceLength, out string? language)
    {
        fenceLength = 0;
        language = null;
        var trimmed = line.AsSpan().TrimStart();
        while (fenceLength < trimmed.Length && trimmed[fenceLength] == '`')
        {
            fenceLength++;
        }

        if (fenceLength < 3)
        {
            fenceLength = 0;
            return false;
        }

        var suffix = trimmed[fenceLength..].Trim();
        language = suffix.IsEmpty ? null : suffix.ToString();
        return true;
    }

    private static bool IsClosingFence(string line, int minimumLength)
    {
        var count = 0;
        while (count < line.Length && line[count] == '`')
        {
            count++;
        }

        return count >= minimumLength && line.AsSpan(count).Trim().IsEmpty;
    }

    private static bool TryReadHeading(string line, out int level, out string content)
    {
        level = 0;
        content = "";
        while (level < line.Length && level < 6 && line[level] == '#')
        {
            level++;
        }

        if (level == 0 || level >= line.Length || !char.IsWhiteSpace(line[level]))
        {
            level = 0;
            return false;
        }

        content = line[level..].Trim();
        return true;
    }

    private static bool IsDivider(string line)
    {
        var compact = line.Replace(" ", "", StringComparison.Ordinal)
            .Replace("\t", "", StringComparison.Ordinal);
        if (compact.Length < 3)
        {
            return false;
        }

        return compact.All(character => character == '-')
            || compact.All(character => character == '*')
            || compact.All(character => character == '_');
    }

    private static bool TryReadQuote(string line, out string content)
    {
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith('>'))
        {
            content = trimmed.Length > 1 && trimmed[1] == ' '
                ? trimmed[2..]
                : trimmed[1..];
            return true;
        }

        content = "";
        return false;
    }

    private static bool TryReadListItem(
        string line,
        out ChatMarkdownBlockKind kind,
        out int level,
        out int number,
        out string content)
    {
        var indentation = line.Length - line.TrimStart().Length;
        var trimmed = line.AsSpan(indentation);
        level = indentation / 2;
        number = 0;
        if (trimmed.Length >= 2
            && trimmed[1] == ' '
            && trimmed[0] is '-' or '*' or '+')
        {
            kind = ChatMarkdownBlockKind.UnorderedListItem;
            content = trimmed[2..].ToString();
            return true;
        }

        var digits = 0;
        while (digits < trimmed.Length && char.IsAsciiDigit(trimmed[digits]))
        {
            digits++;
        }

        if (digits > 0
            && digits + 1 < trimmed.Length
            && trimmed[digits] is '.' or ')'
            && trimmed[digits + 1] == ' '
            && int.TryParse(trimmed[..digits], NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal))
        {
            kind = ChatMarkdownBlockKind.OrderedListItem;
            number = ordinal;
            content = trimmed[(digits + 2)..].ToString();
            return true;
        }

        kind = default;
        level = 0;
        number = 0;
        content = "";
        return false;
    }

    private static bool TryReadLink(
        string text,
        int start,
        out string label,
        out string target,
        out int end)
    {
        label = "";
        target = "";
        end = start;
        var labelEnd = text.IndexOf("](", start + 1, StringComparison.Ordinal);
        if (labelEnd <= start + 1)
        {
            return false;
        }

        var targetEnd = text.IndexOf(')', labelEnd + 2);
        if (targetEnd <= labelEnd + 2)
        {
            return false;
        }

        label = text[(start + 1)..labelEnd];
        target = text[(labelEnd + 2)..targetEnd];
        end = targetEnd + 1;
        return true;
    }

    private static bool TryReadDelimited(
        string text,
        int start,
        out ChatMarkdownRunStyle style,
        out string content,
        out int end)
    {
        foreach (var (delimiter, candidateStyle) in Delimiters)
        {
            if (!text.AsSpan(start).StartsWith(delimiter, StringComparison.Ordinal))
            {
                continue;
            }

            if (delimiter[0] == '_'
                && start > 0
                && char.IsLetterOrDigit(text[start - 1]))
            {
                continue;
            }

            var contentStart = start + delimiter.Length;
            var closing = text.IndexOf(delimiter, contentStart, StringComparison.Ordinal);
            while (closing > contentStart
                   && delimiter[0] == '_'
                   && closing + delimiter.Length < text.Length
                   && char.IsLetterOrDigit(text[closing + delimiter.Length]))
            {
                closing = text.IndexOf(delimiter, closing + delimiter.Length, StringComparison.Ordinal);
            }

            if (closing <= contentStart)
            {
                continue;
            }

            style = candidateStyle;
            content = text[contentStart..closing];
            end = closing + delimiter.Length;
            return true;
        }

        style = default;
        content = "";
        end = start;
        return false;
    }

    private static bool IsEscapable(char character) =>
        character is '\\' or '`' or '*' or '_' or '{' or '}' or '[' or ']' or '(' or ')' or '#' or '+' or '-'
            or '.' or '!';

    private static void FlushPlain(List<ChatMarkdownRun> runs, StringBuilder plain)
    {
        if (plain.Length == 0)
        {
            return;
        }

        runs.Add(new ChatMarkdownRun(plain.ToString(), ChatMarkdownRunStyle.Plain));
        plain.Clear();
    }
}
