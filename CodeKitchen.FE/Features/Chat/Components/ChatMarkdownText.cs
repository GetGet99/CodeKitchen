using Microsoft.UI.Xaml.Documents;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required string Markdown;
    required string AutomationPrefix;
    <root>
        <RichTextBlock IsTextSelectionEnabled=true TextWrapping=Wrap />
    </root>
    """)]
public sealed partial class ChatMarkdownText : IQuickMarkupComponent<UIElement>
{
    private RichTextBlock? _content;

    [QuickMarkupConstructor]
    private void Initialize()
    {
        Init();
        _content = (RichTextBlock)MarkupNode;
        MarkdownProp.Watch(_ => Render());
        Render();
    }

    private void Render()
    {
        if (_content is null)
        {
            return;
        }

        _content.Blocks.Clear();
        var linkIndex = 0;
        foreach (var block in ChatMarkdownParser.Parse(Markdown))
        {
            var paragraph = new Paragraph
            {
                Margin = new Thickness(0, 0, 0, KitchenMetrics.InlineGap)
            };
            switch (block.Kind)
            {
                case ChatMarkdownBlockKind.Heading:
                    paragraph.FontSize = KitchenMetrics.SectionTitleSize;
                    paragraph.FontWeight = FontWeights.SemiBold;
                    AddRuns(paragraph, block.Runs, ref linkIndex, AutomationPrefix, false);
                    break;
                case ChatMarkdownBlockKind.Code:
                    paragraph.FontFamily = new FontFamily("Consolas");
                    AddCode(paragraph, block.CodeText ?? "");
                    break;
                case ChatMarkdownBlockKind.Quote:
                    paragraph.Inlines.Add(new Run { Text = "│ " });
                    AddRuns(paragraph, block.Runs, ref linkIndex, AutomationPrefix, true);
                    break;
                case ChatMarkdownBlockKind.UnorderedListItem:
                    paragraph.TextIndent = block.Level * KitchenMetrics.CardInset;
                    paragraph.Inlines.Add(new Run { Text = "• " });
                    AddRuns(paragraph, block.Runs, ref linkIndex, AutomationPrefix, false);
                    break;
                case ChatMarkdownBlockKind.OrderedListItem:
                    paragraph.TextIndent = block.Level * KitchenMetrics.CardInset;
                    paragraph.Inlines.Add(new Run { Text = $"{block.Number}. " });
                    AddRuns(paragraph, block.Runs, ref linkIndex, AutomationPrefix, false);
                    break;
                case ChatMarkdownBlockKind.Divider:
                    paragraph.Inlines.Add(new Run { Text = "────────" });
                    break;
                default:
                    AddRuns(paragraph, block.Runs, ref linkIndex, AutomationPrefix, false);
                    break;
            }

            _content.Blocks.Add(paragraph);
        }
    }

    private static void AddRuns(
        Paragraph paragraph,
        IReadOnlyList<ChatMarkdownRun> runs,
        ref int linkIndex,
        string automationPrefix,
        bool italic)
    {
        foreach (var item in runs)
        {
            if (item.Style == ChatMarkdownRunStyle.Link
                && item.LinkTarget is not null
                && TryGetSafeUri(item.LinkTarget, out var uri))
            {
                var link = new Hyperlink { NavigateUri = uri };
                link.Inlines.Add(new Run { Text = item.Text });
                AutomationProperties.SetAutomationId(
                    link,
                    $"{automationPrefix}_MarkdownLink_{linkIndex++}");
                AutomationProperties.SetName(link, $"Open link {item.Text}");
                paragraph.Inlines.Add(link);
                continue;
            }

            var text = item.Style == ChatMarkdownRunStyle.Link && item.LinkTarget is not null
                ? $"{item.Text} ({item.LinkTarget})"
                : item.Text;
            var run = new Run { Text = text };
            if (item.Style == ChatMarkdownRunStyle.Code)
            {
                run.FontFamily = new FontFamily("Consolas");
            }

            Inline inline = item.Style switch
            {
                ChatMarkdownRunStyle.Strong => new Bold(),
                ChatMarkdownRunStyle.Emphasis => new Italic(),
                _ => run
            };
            if (inline is Bold bold)
            {
                bold.Inlines.Add(run);
            }
            else if (inline is Italic emphasis)
            {
                emphasis.Inlines.Add(run);
            }
            if (italic && inline is not Italic)
            {
                var wrapper = new Italic();
                wrapper.Inlines.Add(inline);
                inline = wrapper;
            }

            paragraph.Inlines.Add(inline);
        }
    }

    private static void AddCode(Paragraph paragraph, string code)
    {
        var lines = code.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
            {
                paragraph.Inlines.Add(new LineBreak());
            }

            paragraph.Inlines.Add(new Run { Text = lines[index] });
        }
    }

    private static bool TryGetSafeUri(string target, out Uri uri)
    {
        if (Uri.TryCreate(target, UriKind.Absolute, out var parsed)
            && parsed.Scheme is "https" or "http" or "mailto")
        {
            uri = parsed;
            return true;
        }

        uri = null!;
        return false;
    }
}
