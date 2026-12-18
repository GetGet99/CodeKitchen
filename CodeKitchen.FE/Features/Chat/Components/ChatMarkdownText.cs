using System.Text;
using Microsoft.UI.Xaml.Documents;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required string Markdown;
    required string AutomationPrefix;
    <root>
        <StackPanel />
    </root>
    """)]
public sealed partial class ChatMarkdownText : IQuickMarkupComponent<UIElement>
{
    private StackPanel? _content;
    private readonly List<string> _signatures = [];
    private int _linkIndex;

    [QuickMarkupConstructor]
    private void Initialize()
    {
        Init();
        _content = (StackPanel)MarkupNode;
        MarkdownProp.Watch(_ => Render());
        Render();
    }

    private void Render()
    {
        if (_content is null)
        {
            return;
        }

        var blocks = ChatMarkdownParser.Parse(Markdown);
        var signatures = blocks.Select(Signature).ToList();
        var prefix = 0;
        while (prefix < signatures.Count
               && prefix < _signatures.Count
               && signatures[prefix] == _signatures[prefix])
        {
            prefix++;
        }

        while (_content.Children.Count > prefix)
        {
            _content.Children.RemoveAt(_content.Children.Count - 1);
        }

        _linkIndex = blocks.Take(prefix).Sum(block =>
            block.Runs.Count(run => run.Style == ChatMarkdownRunStyle.Link)
            + (block.TableHeader?.Sum(row => row.Count(run => run.Style == ChatMarkdownRunStyle.Link)) ?? 0)
            + (block.TableRows?.Sum(row => row.Sum(cell => cell.Count(run => run.Style == ChatMarkdownRunStyle.Link))) ?? 0));
        for (var index = prefix; index < blocks.Count; index++)
        {
            if (CreateBlock(blocks[index]) is { } element)
            {
                _content.Children.Add(element);
            }
        }

        _signatures.Clear();
        _signatures.AddRange(signatures);
    }

    private static string Signature(ChatMarkdownBlock block)
    {
        var builder = new StringBuilder();
        builder.Append(block.Kind).Append('|').Append(block.Level).Append('|')
            .Append(block.Number).Append('|').Append(block.IsChecked).Append('|')
            .Append(block.CodeLanguage).Append('|').Append(block.CodeText);
        foreach (var run in block.Runs)
        {
            builder.Append('|').Append(run.Style).Append(':').Append(run.Text).Append(':').Append(run.LinkTarget);
        }

        if (block.TableHeader is not null)
        {
            foreach (var cell in block.TableHeader)
            {
                builder.Append("|H");
                foreach (var run in cell)
                {
                    builder.Append(run.Style).Append(':').Append(run.Text).Append(';');
                }
            }
        }

        if (block.TableRows is not null)
        {
            foreach (var row in block.TableRows)
            {
                builder.Append("|R");
                foreach (var cell in row)
                {
                    foreach (var run in cell)
                    {
                        builder.Append(run.Style).Append(':').Append(run.Text).Append(';');
                    }

                    builder.Append('/');
                }
            }
        }

        return builder.ToString();
    }

    private UIElement CreateBlock(ChatMarkdownBlock block)
    {
        return block.Kind switch
        {
            ChatMarkdownBlockKind.Heading => CreateRichText(block, HeadingSize(block.Level), FontWeights.SemiBold),
            ChatMarkdownBlockKind.Code => CreateCode(block),
            ChatMarkdownBlockKind.Quote => CreateQuote(block),
            ChatMarkdownBlockKind.UnorderedListItem => CreateListItem(block, "• "),
            ChatMarkdownBlockKind.OrderedListItem => CreateListItem(block, $"{block.Number}. "),
            ChatMarkdownBlockKind.TaskListItem => CreateListItem(block, block.IsChecked ? "☑ " : "☐ "),
            ChatMarkdownBlockKind.Table => CreateTable(block),
            ChatMarkdownBlockKind.Divider => new Border
            {
                Height = 1,
                Margin = new Thickness(0, KitchenMetrics.InlineGap, 0, KitchenMetrics.InlineGap),
                Background = KitchenTheme.Global.Divider.Value
            },
            _ => CreateRichText(block, null, null)
        };
    }

    private static double? HeadingSize(int level) => level switch
    {
        1 => KitchenMetrics.PageTitleSize,
        2 => KitchenMetrics.SectionTitleSize,
        _ => null
    };

    private RichTextBlock CreateRichText(ChatMarkdownBlock block, double? fontSize, Windows.UI.Text.FontWeight? fontWeight)
    {
        var text = new RichTextBlock
        {
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, KitchenMetrics.InlineGap)
        };
        if (fontSize is { } size)
        {
            text.FontSize = size;
        }

        if (fontWeight is { } weight)
        {
            text.FontWeight = weight;
        }

        var paragraph = new Paragraph();
        AddRuns(paragraph, block.Runs, false);
        text.Blocks.Add(paragraph);
        return text;
    }

    private UIElement CreateQuote(ChatMarkdownBlock block)
    {
        var text = CreateRichText(block, null, null);
        text.Margin = new Thickness(0, 0, 0, KitchenMetrics.InlineGap);
        return new Border
        {
            BorderBrush = KitchenTheme.Global.Accent.Value,
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(KitchenMetrics.ControlGap, 0, 0, 0),
            Child = text
        };
    }

    private RichTextBlock CreateListItem(ChatMarkdownBlock block, string prefix)
    {
        var text = new RichTextBlock
        {
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(block.Level * KitchenMetrics.CardInset, 0, 0, KitchenMetrics.InlineGap)
        };
        var paragraph = new Paragraph();
        paragraph.Inlines.Add(new Run { Text = prefix });
        AddRuns(paragraph, block.Runs, false);
        text.Blocks.Add(paragraph);
        return text;
    }

    private UIElement CreateCode(ChatMarkdownBlock block)
    {
        var panel = new StackPanel { Spacing = KitchenMetrics.InlineGap };
        if (!string.IsNullOrWhiteSpace(block.CodeLanguage))
        {
            panel.Children.Add(new TextBlock
            {
                Text = block.CodeLanguage,
                FontSize = 11,
                Foreground = KitchenTheme.Global.SecondaryText.Value
            });
        }

        var codeText = new TextBlock
        {
            Text = block.CodeText ?? "",
            FontFamily = new FontFamily("Consolas"),
            TextWrapping = TextWrapping.NoWrap,
            IsTextSelectionEnabled = true
        };
        var scroll = new ScrollViewer
        {
            HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Content = codeText
        };
        panel.Children.Add(scroll);
        return new Border
        {
            Background = KitchenTheme.Global.InformationSurface.Value,
            BorderBrush = KitchenTheme.Global.InformationStroke.Value,
            BorderThickness = new Thickness(1, 1, 1, 1),
            CornerRadius = KitchenMetrics.InformationCornerRadius,
            Padding = KitchenMetrics.CardInsets,
            Margin = new Thickness(0, 0, 0, KitchenMetrics.InlineGap),
            Child = panel
        };
    }

    private UIElement CreateTable(ChatMarkdownBlock block)
    {
        var header = block.TableHeader ?? [];
        var grid = new Grid
        {
            Margin = new Thickness(0, 0, 0, KitchenMetrics.InlineGap),
            ColumnSpacing = KitchenMetrics.ControlGap,
            RowSpacing = KitchenMetrics.InlineGap
        };
        for (var column = 0; column < header.Count; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var row = 0; row < (block.TableRows?.Count ?? 0); row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (var column = 0; column < header.Count; column++)
        {
            var cell = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontWeight = FontWeights.SemiBold
            };
            SetCellRuns(cell, header[column]);
            Grid.SetRow(cell, 0);
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }

        if (block.TableRows is not null)
        {
            for (var row = 0; row < block.TableRows.Count; row++)
            {
                for (var column = 0; column < block.TableRows[row].Count; column++)
                {
                    var cell = new TextBlock { TextWrapping = TextWrapping.Wrap };
                    SetCellRuns(cell, block.TableRows[row][column]);
                    Grid.SetRow(cell, row + 1);
                    Grid.SetColumn(cell, column);
                    grid.Children.Add(cell);
                }
            }
        }

        return grid;
    }

    private void SetCellRuns(TextBlock cell, IReadOnlyList<ChatMarkdownRun> runs)
    {
        var builder = new StringBuilder();
        foreach (var run in runs)
        {
            builder.Append(run.Style == ChatMarkdownRunStyle.Link && run.LinkTarget is not null
                ? $"{run.Text} ({run.LinkTarget})"
                : run.Text);
        }

        cell.Text = builder.ToString();
    }

    private void AddRuns(Paragraph paragraph, IReadOnlyList<ChatMarkdownRun> runs, bool italic)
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
                    $"{AutomationPrefix}_MarkdownLink_{_linkIndex++}");
                AutomationProperties.SetName(link, $"Open link {item.Text}");
                paragraph.Inlines.Add(link);
                continue;
            }

            var text = item.Style == ChatMarkdownRunStyle.Link && item.LinkTarget is not null
                ? $"{item.Text} ({item.LinkTarget})"
                : item.Text;
            var run = new Run { Text = text };
            if (item.Style is ChatMarkdownRunStyle.Code or ChatMarkdownRunStyle.StrongCode)
            {
                run.FontFamily = new FontFamily("Consolas");
            }

            Inline inline = run;
            var style = item.Style;
            if (style is ChatMarkdownRunStyle.Strikethrough
                or ChatMarkdownRunStyle.StrongStrikethrough
                or ChatMarkdownRunStyle.EmphasisStrikethrough
                or ChatMarkdownRunStyle.StrongEmphasisStrikethrough)
            {
                var strikethrough = new Span
                {
                    TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough
                };
                strikethrough.Inlines.Add(inline);
                inline = strikethrough;
            }

            if (style is ChatMarkdownRunStyle.Emphasis or ChatMarkdownRunStyle.StrongEmphasis
                or ChatMarkdownRunStyle.EmphasisStrikethrough
                or ChatMarkdownRunStyle.StrongEmphasisStrikethrough)
            {
                var emphasis = new Italic();
                emphasis.Inlines.Add(inline);
                inline = emphasis;
            }

            if (style is ChatMarkdownRunStyle.Strong or ChatMarkdownRunStyle.StrongEmphasis
                or ChatMarkdownRunStyle.StrongCode or ChatMarkdownRunStyle.StrongStrikethrough
                or ChatMarkdownRunStyle.StrongEmphasisStrikethrough)
            {
                var bold = new Bold();
                bold.Inlines.Add(inline);
                inline = bold;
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
