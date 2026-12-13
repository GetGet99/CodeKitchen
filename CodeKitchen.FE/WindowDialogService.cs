namespace CodeKitchen.FE;

public sealed class WindowDialogService
{
    private readonly Window _window;

    public WindowDialogService(Window window)
    {
        _window = window;
    }

    public async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        dialog.XamlRoot = _window.Content?.XamlRoot
            ?? throw new InvalidOperationException("The window has no XamlRoot.");
        return await dialog.ShowAsync();
    }
}
