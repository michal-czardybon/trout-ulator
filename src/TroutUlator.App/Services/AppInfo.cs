namespace TroutUlator.App.Services;

public static class AppInfo
{
    public const string Name = "Trout-ulator";

    /// <summary>Settings folder name (under %APPDATA% / ~/.config).</summary>
    public const string FolderName = "Trout-ulator";

    public static string Version => typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "";
}
