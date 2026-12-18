using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    bool ErrorExpandedShowLog = true;
    bool ErrorCollapsedShowLog;
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Feedback"
                         Description="Operation banners, toasts, inline errors, and loading presentations." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="OperationFeedBanner — running" />
                <OperationFeedBanner IsRunning=true CurrentLabel="Gallery sample — starting order"
                                     LogToggleRequested+=`OnRunningToggleAsync` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="OperationFeedBanner — error with log expanded" />
                <OperationFeedBanner ErrorMessage="Gallery sample operation failed."
                                     LogTail=`"Gallery sample log tail line one.\nGallery sample log tail line two."`
                                     ShowLog=`ErrorExpandedShowLog`
                                     LogToggleRequested+=`ToggleExpandedLogAsync` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="OperationFeedBanner — error collapsed" />
                <OperationFeedBanner ErrorMessage="Gallery sample operation failed with the log collapsed."
                                     LogTail="Gallery sample hidden log tail."
                                     ShowLog=`ErrorCollapsedShowLog`
                                     LogToggleRequested+=`ToggleCollapsedLogAsync` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ToastBanner" />
                <ToastBanner Message=`toasts.LatestMessage` />
                <Button Content="Show gallery toast" AutomationProperties.AutomationId="GalleryToastShow"
                        HorizontalAlignment=Left @Click+=`ShowToastAsync()` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Error-path samples" />
                <InlineError Message="Gallery sample inline error." Detail="Gallery sample detail for the error path." />
                <LoadingState Label="Gallery loading — inactive error path" IsActive=false />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class FeedbackSection : IQuickMarkupComponent<UIElement>
{
    private GalleryEventLog log = null!;
    private ToastsState toasts = null!;

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog, ToastsState galleryToasts)
    {
        log = galleryLog;
        toasts = galleryToasts;
        Init(galleryLog, galleryToasts);
    }

    private Task OnRunningToggleAsync()
    {
        log.Add("Feedback.OperationLogToggle running");
        return Task.CompletedTask;
    }

    private Task ToggleExpandedLogAsync()
    {
        ErrorExpandedShowLog = !ErrorExpandedShowLog;
        log.Add($"Feedback.OperationLogToggle expanded showLog={ErrorExpandedShowLog}");
        return Task.CompletedTask;
    }

    private Task ToggleCollapsedLogAsync()
    {
        ErrorCollapsedShowLog = !ErrorCollapsedShowLog;
        log.Add($"Feedback.OperationLogToggle collapsed showLog={ErrorCollapsedShowLog}");
        return Task.CompletedTask;
    }

    private Task ShowToastAsync()
    {
        toasts.Add("Gallery sample toast.");
        log.Add("Feedback.ToastShown");
        return Task.CompletedTask;
    }
}
