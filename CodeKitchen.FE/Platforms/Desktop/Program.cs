using CodeKitchen.FE.Gallery;
using Uno.UI.Hosting;

namespace CodeKitchen.FE;

internal class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        App.InitializeLogging();

        var launch = GalleryLaunchOptions.Parse(args,
            Environment.GetEnvironmentVariable("CODEKITCHEN_GALLERY"));
        var host = UnoPlatformHostBuilder.Create()
            .App(() => new App(launch))
            .UseX11()
            .UseLinuxFrameBuffer()
            .UseMacOS()
            .UseWin32()
            .Build();

        host.Run();
    }
}
