namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Forms and dialogs"
                         Description="Form components and the real awaited dialog hosts. Confirming logs intent and changes nothing." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="CreateOrderForm" />
                <TextBlock Text="Valid draft:" Foreground=`theme.SecondaryText.Value` />
                <CreateOrderForm Title="Gallery order — draft" CreateWithBench=true />
                <TextBlock Text="Validation message:" Foreground=`theme.SecondaryText.Value` />
                <CreateOrderForm Title="" CreateWithBench=false ValidationMessage="Gallery sample: enter an order title." />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="StartOrderForm" />
                <StartOrderForm SelectedBaseRef="main" BaseRefOptions=`BaseRefOptions` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="BenchRemovalForm" />
                <BenchRemovalForm Prompt=`AvailablePrompt` />
                <BenchRemovalForm Prompt=`DirtyPrompt` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Dialog hosts" />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <Button Content="Open create dialog" AutomationProperties.AutomationId="GalleryCreateDialog"
                            @Click+=`await OpenCreateDialogAsync()` />
                    <Button Content="Open start dialog" AutomationProperties.AutomationId="GalleryStartDialog"
                            @Click+=`await OpenStartDialogAsync()` />
                    <Button Content="Open remove dialog" AutomationProperties.AutomationId="GalleryRemoveDialog"
                            @Click+=`await OpenRemoveDialogAsync()` />
                    <Button Content="Open destructive confirmation" AutomationProperties.AutomationId="GalleryDestructiveDialog"
                            @Click+=`await OpenDestructiveDialogAsync()` />
                </StackPanel>
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class FormsSection : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private GalleryEventLog log = null!;
    private WindowDialogService dialogs = null!;

    private readonly IReadOnlyList<string> BaseRefOptions = GallerySampleData.BaseRefOptions();
    private readonly BenchRemovalPrompt AvailablePrompt = GallerySampleData.AvailableRemovalPrompt();
    private readonly BenchRemovalPrompt DirtyPrompt = GallerySampleData.DirtyRemovalPrompt();

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog, WindowDialogService windowDialogs)
    {
        log = galleryLog;
        dialogs = windowDialogs;
        Init(galleryLog, windowDialogs);
    }

    private async Task OpenCreateDialogAsync()
    {
        var form = new CreateOrderForm("Gallery order — from dialog", false);
        var dialog = new ContentDialog
        {
            Title = "New order",
            Content = form.MarkupNode,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var titleIsValid = !string.IsNullOrWhiteSpace(form.Title);
            form.ValidationMessage = titleIsValid ? null : "Enter an order title.";
            args.Cancel = !titleIsValid;
        };
        try
        {
            var result = await dialogs.ShowAsync(dialog);
            log.Add($"Forms.CreateDialog result={result} title='{form.Title}' withBench={form.CreateWithBench}");
        }
        finally
        {
            form.DisposeEffects();
        }
    }

    private async Task OpenStartDialogAsync()
    {
        var form = new StartOrderForm("main", BaseRefOptions);
        var dialog = new ContentDialog
        {
            Title = "Start gallery order",
            Content = form.MarkupNode,
            PrimaryButtonText = "Start",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        try
        {
            var result = await dialogs.ShowAsync(dialog);
            log.Add($"Forms.StartDialog result={result} baseRef='{form.SelectedBaseRef}'");
        }
        finally
        {
            form.DisposeEffects();
        }
    }

    private async Task OpenRemoveDialogAsync()
    {
        var prompt = AvailablePrompt;
        var form = new BenchRemovalForm(prompt);
        var dialog = new ContentDialog
        {
            Title = prompt.Title,
            Content = form.MarkupNode,
            PrimaryButtonText = prompt.PrimaryText,
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, $"GalleryBenchDeleteDialog_{prompt.BenchNumber}");
        try
        {
            var result = await dialogs.ShowAsync(dialog);
            log.Add($"Forms.RemoveDialog result={result} bench={prompt.BenchNumber:D2}");
        }
        finally
        {
            form.DisposeEffects();
        }
    }

    private async Task OpenDestructiveDialogAsync()
    {
        var dialog = new ContentDialog
        {
            Title = "Discard changes and abandon gallery order?",
            Content = new TextBlock
            {
                Text = "Gallery sample confirmation. Confirming logs intent and changes nothing.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Discard and abandon",
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        var result = await dialogs.ShowAsync(dialog);
        log.Add($"Forms.DestructiveDialog result={result}");
    }
}
