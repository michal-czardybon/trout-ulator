using Avalonia;
using TroutUlator.App.Services;

namespace TroutUlator.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        DllSearch.LeaveOutCurrentFolder(); // before anything loads a native library
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
