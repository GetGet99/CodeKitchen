using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery;

public sealed class GalleryComposition : IDisposable
{
    private readonly GalleryLaunchOptions _launch;
    private readonly WindowDialogService _dialogs;
    private readonly GalleryEventLog _log = new();
    private readonly ToastsState _toasts = new();
    private GalleryShell? _shell;
    private bool _disposed;

    public GalleryComposition(GalleryLaunchOptions launch, WindowDialogService dialogs)
    {
        _launch = launch;
        _dialogs = dialogs;
    }

    public GalleryEventLog Log => _log;

    public UIElement CreateShell()
    {
        _shell ??= new GalleryShell(_launch, _log, _dialogs, _toasts);
        return _shell.MarkupNode;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _shell?.Dispose();
        _shell = null;
        _toasts.Dispose();
    }
}
