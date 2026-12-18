namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Foundations"
                         Description="KitchenTheme brushes and KitchenMetrics tokens exactly as the product resolves them." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="KitchenTheme brushes" />
                <TextBlock Text="Brush chip beside its role name. A missing brush in the current theme shows an explicit note." TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                foreach (var row in `BrushRows`; `row.Name`) {
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap` VerticalAlignment=Center>
                        <Border Width=36 Height=36 CornerRadius=`KitchenMetrics.InformationCornerRadius`
                                Background=`row.Brush.Value`
                                BorderBrush=`theme.Divider.Value` BorderThickness=1 />
                        <TextBlock Text=`row.Name` VerticalAlignment=Center />
                        <TextBlock Text="no brush in current theme" Visibility=`Vis(row.Brush.Value is null)`
                                   Foreground=`theme.SecondaryText.Value` VerticalAlignment=Center />
                    </StackPanel>
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="KitchenMetrics tokens" />
                <TextBlock Text="Every token is listed by referencing the constant itself. Adding a token requires adding its row here." TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                foreach (var row in `MetricRows`; `row.Name`) {
                    <TextBlock Text=`$"{row.Name}: {row.Value}"` />
                }
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class FoundationsSection : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private GalleryEventLog log = null!;

    private static readonly IReadOnlyList<(string Name, Reference<Brush?> Brush)> BrushRows =
    [
        ("PrimaryText", KitchenTheme.Global.PrimaryText),
        ("SecondaryText", KitchenTheme.Global.SecondaryText),
        ("Accent", KitchenTheme.Global.Accent),
        ("Divider", KitchenTheme.Global.Divider),
        ("InformationSurface", KitchenTheme.Global.InformationSurface),
        ("Success", KitchenTheme.Global.Success),
        ("Caution", KitchenTheme.Global.Caution),
        ("Attention", KitchenTheme.Global.Attention),
        ("Critical", KitchenTheme.Global.Critical),
        ("SuccessSurface", KitchenTheme.Global.SuccessSurface),
        ("AttentionSurface", KitchenTheme.Global.AttentionSurface),
        ("CriticalSurface", KitchenTheme.Global.CriticalSurface),
        ("InformationStroke", KitchenTheme.Global.InformationStroke)
    ];

    private static readonly IReadOnlyList<(string Name, string Value)> MetricRows =
    [
        ("InlineGap", KitchenMetrics.InlineGap.ToString()),
        ("IconTextGap", KitchenMetrics.IconTextGap.ToString()),
        ("CompactGap", KitchenMetrics.CompactGap.ToString()),
        ("CompactIconSize", KitchenMetrics.CompactIconSize.ToString()),
        ("ControlGap", KitchenMetrics.ControlGap.ToString()),
        ("CardInset", KitchenMetrics.CardInset.ToString()),
        ("OrderCardGap", KitchenMetrics.OrderCardGap.ToString()),
        ("SectionGap", KitchenMetrics.SectionGap.ToString()),
        ("PageInset", KitchenMetrics.PageInset.ToString()),
        ("LargeSectionGap", KitchenMetrics.LargeSectionGap.ToString()),
        ("PageTitleSize", KitchenMetrics.PageTitleSize.ToString()),
        ("SectionTitleSize", KitchenMetrics.SectionTitleSize.ToString()),
        ("ContentMaxWidth", KitchenMetrics.ContentMaxWidth.ToString()),
        ("ChatContentMaxWidth", KitchenMetrics.ChatContentMaxWidth.ToString()),
        ("FormFieldWidth", KitchenMetrics.FormFieldWidth.ToString()),
        ("OrderCardMinWidth", KitchenMetrics.OrderCardMinWidth.ToString()),
        ("OrderCardMaxWidth", KitchenMetrics.OrderCardMaxWidth.ToString()),
        ("ProgressIndicatorSize", KitchenMetrics.ProgressIndicatorSize.ToString()),
        ("LoadingIndicatorSize", KitchenMetrics.LoadingIndicatorSize.ToString()),
        ("InformationCornerRadius", KitchenMetrics.InformationCornerRadius.ToString()),
        ("IconActionPadding", KitchenMetrics.IconActionPadding.ToString()),
        ("PageInsets", KitchenMetrics.PageInsets.ToString()),
        ("CardInsets", KitchenMetrics.CardInsets.ToString())
    ];

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
}
