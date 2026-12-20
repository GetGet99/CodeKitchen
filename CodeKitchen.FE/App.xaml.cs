using Microsoft.Extensions.DependencyInjection;
using CodeKitchen.FE.Composition;
using CodeKitchen.FE.Features.Terminals;
using CodeKitchen.FE.Gallery;
using Microsoft.UI.Windowing;

namespace CodeKitchen.FE;

public partial class App : global::Microsoft.UI.Xaml.Application
{
    private ServiceProvider? _provider;
    private GalleryComposition? _gallery;
    private readonly List<KitchenWindowLifetime> _kitchenWindows = [];
    private readonly SemaphoreSlim _windowLifecycleGate = new(1, 1);
    private readonly GalleryLaunchOptions _launch;

    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
        : this(GalleryLaunchOptions.Disabled)
    {
    }

    public App(GalleryLaunchOptions launch)
    {
        _launch = launch;
        this.InitializeComponent();
    }

    protected Window? MainWindow { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ReactiveInitializer.InitReactiveScheduler();

        var mainWindow = CreateWindow();
        MainWindow = mainWindow;

        if (_launch.IsGallery)
        {
            _gallery = new GalleryComposition(_launch, new WindowDialogService(mainWindow));
            mainWindow.Closed += (_, _) => _gallery?.Dispose();
            mainWindow.Child = _gallery.CreateShell();
            mainWindow.Activate();
            return;
        }

        var lifetime = AttachKitchenWindow(mainWindow);
        lifetime.StartupTask = InitializeUiAsync(lifetime);
    }

    private MicaWindow CreateWindow()
    {
        var window = new MicaWindow();
#if DEBUG
        window.UseStudio();
#endif
        window.SetWindowIcon();
        return window;
    }

    private KitchenWindowLifetime AttachKitchenWindow(MicaWindow window)
    {
        var lifetime = new KitchenWindowLifetime(window);
        _kitchenWindows.Add(lifetime);
        window.AppWindow.Closing += (_, args) => OnWindowClosing(lifetime, args);
        window.Closed += (_, _) => OnWindowClosed(lifetime);
        window.Activate();
        return lifetime;
    }

    private void OnWindowClosed(KitchenWindowLifetime lifetime)
    {
        _kitchenWindows.Remove(lifetime);
        if (ReferenceEquals(MainWindow, lifetime.Window))
        {
            MainWindow = _kitchenWindows.FirstOrDefault()?.Window;
        }
    }

    private void OnWindowClosing(KitchenWindowLifetime lifetime, AppWindowClosingEventArgs args)
    {
        if (lifetime.AllowWindowClose)
        {
            return;
        }

        args.Cancel = true;
        lifetime.CloseTask ??= CompleteWindowCloseAsync(lifetime);
    }

    private async Task CompleteWindowCloseAsync(KitchenWindowLifetime lifetime)
    {
        try
        {
            await lifetime.StartupTask;

            if (lifetime.Ui is not null && !await lifetime.Ui.CloseForWindowAsync())
            {
                return;
            }

            if (lifetime.Ui is { } ui)
            {
                ui.ContentChanged -= lifetime.SetContent;
                ui.ActivationRequested -= lifetime.Window.Activate;
                ui.NewWindowRequested -= CreateNewWindowAsync;
                lifetime.Ui = null;
            }

            if (lifetime.Scope is { } scope)
            {
                await scope.DisposeAsync();
                lifetime.Scope = null;
            }

            await _windowLifecycleGate.WaitAsync();
            try
            {
                var removed = _kitchenWindows.Remove(lifetime);
                try
                {
                    if (_kitchenWindows.Count == 0 && _provider is not null)
                    {
                        await _provider.DisposeAsync();
                        _provider = null;
                    }

                    lifetime.AllowWindowClose = true;
                    lifetime.Window.Close();
                }
                catch
                {
                    if (removed)
                    {
                        _kitchenWindows.Add(lifetime);
                    }

                    throw;
                }
            }
            finally
            {
                _windowLifecycleGate.Release();
            }
        }
        catch (Exception ex)
        {
            _provider?.GetService<ILogger<App>>()?.LogError(ex, "Window shutdown could not complete.");
            await ShowWindowShutdownFailureAsync(lifetime.Window, ex.Message);
        }
        finally
        {
            lifetime.CloseTask = null;
        }
    }

    private async Task InitializeUiAsync(KitchenWindowLifetime lifetime)
    {
        try
        {
            _provider ??= new ServiceCollection()
                .AddLogging(builder =>
                {
#if DEBUG
                    builder.AddConsole();
                    builder.SetMinimumLevel(LogLevel.Information);
                    builder.AddFilter("Uno", LogLevel.Warning);
                    builder.AddFilter("Windows", LogLevel.Warning);
                    builder.AddFilter("Microsoft", LogLevel.Warning);
#endif
                })
                .AddCodeKitchenHosting()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

            var scope = _provider.CreateAsyncScope();
            lifetime.Scope = scope;
            var services = scope.ServiceProvider;
            var runtime = services.GetRequiredService<IKitchenRuntime>();
            var ui = new KitchenUiComposition(
                runtime,
                new WindowDialogService(lifetime.Window),
                new WindowFolderPickerService(lifetime.Window),
                services.GetRequiredService<ILogger<KitchenUiComposition>>(),
                services.GetRequiredService<ILogger<OrderTerminalTransport>>());
            lifetime.Ui = ui;
            ui.ContentChanged += lifetime.SetContent;
            ui.ActivationRequested += lifetime.Window.Activate;
            ui.NewWindowRequested += CreateNewWindowAsync;
            lifetime.Window.Child = await ui.CreatePickerAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _provider?.GetService<ILogger<App>>()?.LogCritical(ex, "The application UI could not be initialized.");
            lifetime.Window.Child = new TextBlock { Text = "CodeKitchen could not be initialized." };
        }
    }

    private async Task CreateNewWindowAsync()
    {
        await _windowLifecycleGate.WaitAsync();
        KitchenWindowLifetime lifetime;
        try
        {
            lifetime = AttachKitchenWindow(CreateWindow());
            lifetime.StartupTask = InitializeUiAsync(lifetime);
        }
        finally
        {
            _windowLifecycleGate.Release();
        }

        await lifetime.StartupTask;
    }

    private async Task ShowWindowShutdownFailureAsync(MicaWindow window, string message)
    {
        var dialog = new ContentDialog
        {
            Title = "CodeKitchen could not close",
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "OK"
        };
        AutomationProperties.SetAutomationId(dialog, "ApplicationShutdownFailure");
        try
        {
            await new WindowDialogService(window).ShowAsync(dialog);
        }
        catch (Exception dialogError)
        {
            _provider?.GetService<ILogger<App>>()?.LogError(
                dialogError,
                "The window shutdown failure could not be displayed.");
        }
    }

    private sealed class KitchenWindowLifetime(MicaWindow window)
    {
        public MicaWindow Window { get; } = window;

        public AsyncServiceScope? Scope { get; set; }

        public KitchenUiComposition? Ui { get; set; }

        public Task StartupTask { get; set; } = Task.CompletedTask;

        public Task? CloseTask { get; set; }

        public bool AllowWindowClose { get; set; }

        public void SetContent(UIElement content) => Window.Child = content;
    }

    /// <summary>
    /// Configures global Uno Platform logging
    /// </summary>
    public static void InitializeLogging()
    {
#if DEBUG
        var factory = LoggerFactory.Create(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddFilter("Uno", LogLevel.Warning);
            builder.AddFilter("Windows", LogLevel.Warning);
            builder.AddFilter("Microsoft", LogLevel.Warning);
        });

        global::Uno.Extensions.LogExtensionPoint.AmbientLoggerFactory = factory;

#if HAS_UNO
        global::Uno.UI.Adapter.Microsoft.Extensions.Logging.LoggingAdapter.Initialize();
#endif
#endif
    }
}
