using Windows.Storage.Pickers;

namespace CodeKitchen.FE;

public sealed class WindowFolderPickerService
{
#if WINDOWS
    private readonly Window _window;
#endif

    public WindowFolderPickerService(Window window)
    {
#if WINDOWS
        _window = window;
#endif
    }

    public async Task<string?> PickRepositoryFolderAsync()
    {
        var picker = new FolderPicker
        {
            CommitButtonText = "Open repository",
            SuggestedStartLocation = PickerLocationId.ComputerFolder
        };
        picker.FileTypeFilter.Add("*");
#if WINDOWS
        WinRT.Interop.InitializeWithWindow.Initialize(
            picker,
            WinRT.Interop.WindowNative.GetWindowHandle(_window));
#endif
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }
}
