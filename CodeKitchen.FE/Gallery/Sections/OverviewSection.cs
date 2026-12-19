namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Gallery overview"
                         Description="Every shipped component in every meaningful state, fed by deterministic fake data. No kitchen is open." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="How to open a section" />
                <TextBlock Text="Launch with --gallery, --gallery=<section>, --gallery <section>, or CODEKITCHEN_GALLERY=<section>. Closing the window exits the Gallery and discards all local state." TextWrapping=Wrap />
                <TextBlock Text="Sections: overview, foundations, shared, controls, orders, benches, chat, terminals, forms, feedback. An unknown section name opens Overview with a warning banner." TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Fake-data rules" />
                <TextBlock Text="Sample titles are labelled as gallery samples, paths live under a gallery folder, and timestamps are fixed constants. Nothing in the Gallery reads the clock, opens a kitchen, runs git, or starts a process." TextWrapping=Wrap />
                <TextBlock Text="Component events terminate in the event log in the footer. Mutation-looking actions log intent and change no sample state." TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Reviewing a change" />
                <TextBlock Text="Use the theme buttons in the header to check light and dark rendering, resize the window to a narrow width, and drive samples by automation ID. A screenshot always shows the Gallery banner stating that the data is fake." TextWrapping=Wrap />
                <Button Content="Log an overview interaction" AutomationProperties.AutomationId="GalleryOverviewLog"
                        HorizontalAlignment=Left @Click+=`LogInteraction()` />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class OverviewSection : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private GalleryEventLog log = null!;

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private Task LogInteraction()
    {
        log.Add("Overview.Interaction");
        return Task.CompletedTask;
    }
}
