using Microsoft.Extensions.DependencyInjection;
using CodeKitchen.FE.Composition;
using CodeKitchen.FE.Gallery;

namespace CodeKitchen.FE;

public partial class App : global::Microsoft.UI.Xaml.Application
{
    private ServiceProvider? _provider;
    private KitchenUiComposition? _currentUi;
    private GalleryComposition? _gallery;
    private Task? _startupTask;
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

        var mainWindow = new MicaWindow();
        MainWindow = mainWindow;
#if DEBUG
        mainWindow.UseStudio();
#endif

        mainWindow.SetWindowIcon();
        mainWindow.Activate();

        if (_launch.IsGallery)
        {
            _gallery = new GalleryComposition(_launch, new WindowDialogService(mainWindow));
            mainWindow.Closed += (_, _) => _gallery?.Dispose();
            mainWindow.Child = _gallery.CreateShell();
            return;
        }

        _startupTask = InitializeUiAsync(mainWindow);
    }

    private async Task InitializeUiAsync(MicaWindow window)
    {
        try
        {
            _provider = new ServiceCollection()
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
                .BuildServiceProvider();
            var runtime = _provider.GetRequiredService<IKitchenRuntime>();
            _currentUi = new KitchenUiComposition(
                runtime,
                new WindowDialogService(window),
                new WindowFolderPickerService(window),
                _provider.GetRequiredService<ILogger<KitchenUiComposition>>());
            _currentUi.ContentChanged += content => window.Child = content;
            _currentUi.ActivationRequested += window.Activate;
            window.Child = await _currentUi.CreatePickerAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _provider?.GetService<ILogger<App>>()?.LogCritical(ex, "The application UI could not be initialized.");
            window.Child = new TextBlock { Text = "CodeKitchen could not be initialized." };
        }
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
