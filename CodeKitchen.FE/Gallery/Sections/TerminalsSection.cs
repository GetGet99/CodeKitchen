using System.Text;
using UnoTerminal.Contracts;
using UnoTerminal.FE;

namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    using UnoTerminal.FE;
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Embedded terminals"
                         Description="Deterministic terminal surfaces driven by fake in-memory transports." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Running session" />
                <TextBlock Text="This surface receives fixed sample output and records input intent only."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                runningTerminal = <TerminalControl Height=240 IsTabStop=true
                                                    AutomationProperties.Name="Gallery running terminal"
                                                    AutomationProperties.AutomationId="GalleryTerminalRunning" />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <Button Content="Write sample output"
                            AutomationProperties.AutomationId="GalleryTerminalOutput"
                            @Click+=`WriteSampleOutput()` />
                    <Button Content="End sample session"
                            AutomationProperties.AutomationId="GalleryTerminalEnd"
                            @Click+=`EndSampleSession()` />
                </StackPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Exited session" />
                <TextBlock Text="The retained emulator screen remains visible after the fake transport closes."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                exitedTerminal = <TerminalControl Height=200 IsTabStop=true
                                                   AutomationProperties.Name="Gallery exited terminal"
                                                   AutomationProperties.AutomationId="GalleryTerminalExited" />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Error state and narrow layout" />
                <InlineError Message="The sample process reported an output error. No process was started."
                             />
                <TextBlock Text="Resize the Gallery window to review terminal focus and layout at a narrow width."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class TerminalsSection : IQuickMarkupComponent<UIElement>
{
    private GalleryEventLog log = null!;
    private KitchenTheme theme = KitchenTheme.Global;
    private FakeTerminalTransport runningTransport = null!;
    private FakeTerminalTransport exitedTransport = null!;

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
        runningTransport = new FakeTerminalTransport("Running", log);
        exitedTransport = new FakeTerminalTransport("Exited", log);
        runningTerminal.AttachTransport(runningTransport);
        runningTransport.Emit("\u001b[1;32mCodeKitchen terminal sample\u001b[0m\r\n$ ");
        exitedTerminal.AttachTransport(exitedTransport);
        exitedTransport.Emit("Process output retained after exit.\r\n");
        exitedTransport.Complete();
    }

    private void WriteSampleOutput()
    {
        runningTransport.Emit("sample output\r\n$ ");
        log.Add("Terminal.Running.OutputWritten");
    }

    private void EndSampleSession()
    {
        runningTransport.Complete();
        log.Add("Terminal.Running.Exited");
    }

    private sealed class FakeTerminalTransport(string name, GalleryEventLog log) : ITerminalTransport
    {
        public event Action<ReadOnlyMemory<byte>>? OutputReceived;

        public event Action? Closed;

        public void Write(ReadOnlySpan<byte> data) =>
            log.Add($"Terminal.{name}.InputBytes {data.Length}");

        public void Resize(TerminalSize size) =>
            log.Add($"Terminal.{name}.Resize {size.Cols}x{size.Rows}");

        public void Emit(string text) =>
            OutputReceived?.Invoke(Encoding.UTF8.GetBytes(text));

        public void Complete() => Closed?.Invoke();
    }
}
