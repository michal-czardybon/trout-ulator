using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using TroutUlator.App.Services;
using TroutUlator.App.Views;

namespace TroutUlator.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        AccessKeys.Register();
        ContextMenus.Register();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var settings = SettingsStore.Load();
        Loc.Load(settings.Language);
        ApplyTheme(settings.Theme);
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // A bug in one command must not take the program down with it.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                ErrorLog.Write(e.Exception);
                e.Handled = true;
                (desktop.MainWindow as MainWindow)?.ReportError(e.Exception);
            };
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
            desktop.MainWindow = new MainWindow(settings);
        }
        base.OnFrameworkInitializationCompleted();
    }

    public static void ApplyTheme(AppTheme theme)
    {
        if (Current is null) return;
        Current.RequestedThemeVariant = theme switch { AppTheme.Dark => ThemeVariant.Dark, AppTheme.Light => ThemeVariant.Light, _ => ThemeVariant.Default };
    }
}
