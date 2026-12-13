using Microsoft.Extensions.DependencyInjection;
using CodeKitchen.FE.Composition;

namespace CodeKitchen.FE;

public partial class App : global::Microsoft.UI.Xaml.Application
{
    private ServiceProvider? _provider;
    private KitchenUiComposition? _currentUi;

    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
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

        _provider = new ServiceCollection()
            .AddCodeKitchenHosting()
            .BuildServiceProvider();
        var runtime = _provider.GetRequiredService<IKitchenRuntime>();
        _currentUi = new KitchenUiComposition(runtime);
        _currentUi.ContentChanged += content => mainWindow.Child = content;
        mainWindow.Child = _currentUi.CreatePicker();

        mainWindow.SetWindowIcon();
        mainWindow.Activate();
    }

    /// <summary>
    /// Configures global Uno Platform logging
    /// </summary>
    public static void InitializeLogging()
    {
#if DEBUG
        var factory = LoggerFactory.Create(builder =>
        {
#if __WASM__
            builder.AddProvider(new global::Uno.Extensions.Logging.WebAssembly.WebAssemblyConsoleLoggerProvider());
#elif __IOS__
            builder.AddProvider(new global::Uno.Extensions.Logging.OSLogLoggerProvider());
            builder.AddConsole();
#else
            builder.AddConsole();
#endif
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
