namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Shared components"
                         Description="Domain-neutral design-system components in their meaningful states." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="PageHeading" />
                <PageHeading Title="Gallery page heading" Description="With a description rendered in secondary text." />
                <PageHeading Title="Gallery heading without description" />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="EmptyState" />
                <EmptyState Title="Gallery empty state" Message="Gallery sample message shown when there is nothing to list." />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="LoadingState" />
                <LoadingState Label="Gallery loading — active" IsActive=true />
                <LoadingState Label="Gallery loading — inactive" IsActive=false />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="InlineError" />
                <InlineError Message="Gallery sample error without detail." />
                <InlineError Message="Gallery sample error with detail." Detail="Gallery sample detail explains the next step." />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="IconActionButton" />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <IconActionButton Icon=`Symbol.View` IconSize=`KitchenMetrics.CompactIconSize`
                                      ToolTip="Gallery view sample" AccessibleName="Gallery view sample"
                                      AutomationId="GalleryIconView" Invoked+=`LogIconAsync` />
                    <IconActionButton Icon=`Symbol.Delete` IconSize=`KitchenMetrics.CompactIconSize`
                                      ToolTip="Gallery delete sample" AccessibleName="Gallery delete sample"
                                      AutomationId="GalleryIconDelete" Invoked+=`LogIconAsync` />
                </StackPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="SymbolGlyph" />
                <WrapPanel>
                    foreach (var symbol in `Symbols`; `symbol`) {
                        <SymbolGlyph Symbol=`symbol` FontSize=`KitchenMetrics.SectionTitleSize` Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.ControlGap)` />
                    }
                </WrapPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="StatusLabel — every tone" />
                <StatusLabel Label="Gallery neutral" Tone=`StatusTone.Neutral` Icon=`Symbol.Message` />
                <StatusLabel Label="Gallery success" Tone=`StatusTone.Success` Icon=`Symbol.CheckMark` />
                <StatusLabel Label="Gallery caution" Tone=`StatusTone.Caution` Icon=`Symbol.Important` />
                <StatusLabel Label="Gallery attention" Tone=`StatusTone.Attention` Icon=`Symbol.Play` />
                <StatusLabel Label="Gallery critical" Tone=`StatusTone.Critical` Icon=`Symbol.Cancel` />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class SharedComponentsSection : IQuickMarkupComponent<UIElement>
{
    private GalleryEventLog log = null!;

    private static readonly IReadOnlyList<Symbol> Symbols =
    [
        Symbol.View,
        Symbol.Folder,
        Symbol.Library,
        Symbol.Setting,
        Symbol.Cancel,
        Symbol.Play,
        Symbol.CheckMark,
        Symbol.Help,
        Symbol.Important,
        Symbol.Edit,
        Symbol.Delete,
        Symbol.More,
        Symbol.Clock,
        Symbol.Message,
        Symbol.Permissions,
        Symbol.Sync,
        Symbol.Terminal,
        Symbol.Globe,
        Symbol.Bullets,
        Symbol.OpenLocal,
        Symbol.Repair,
        Symbol.UnPin,
        Symbol.Accept,
        Symbol.Code
    ];

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private Task LogIconAsync()
    {
        log.Add("Shared.IconActionButton.Invoked");
        return Task.CompletedTask;
    }
}
