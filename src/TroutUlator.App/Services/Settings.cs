using System.Text.Json;
using System.Text.Json.Serialization;

namespace TroutUlator.App.Services;

public enum AppTheme { Dark, System, Light }

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public string Language { get; set; } = Loc.SystemDefault;
    public bool Degrees { get; set; }
    public bool OnTop { get; set; }

    public double WindowWidth { get; set; } = 480;
    public double WindowHeight { get; set; } = 760;
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }
    public double ChartWidth { get; set; } = 820;
    public double ChartHeight { get; set; } = 620;
}

/// <summary>A part of an answer that can be clicked: what is shown, and what a click writes into the line.</summary>
public sealed record Piece(string Text, string Insert)
{
    /// <summary>What is copied, when it is neither: the 5 of "a = 5", where a click writes the name.</summary>
    public string? Value { get; init; }
}

/// <summary>A line of the console and its answer.</summary>
public sealed record Entry(string Input, IReadOnlyList<Piece> Answer, string Note = "");

/// <summary>What was calculated, and the user's values and functions: both come back at the next start.</summary>
public sealed class Notebook
{
    public const int MaxEntries = 500;
    public List<Entry> Entries { get; set; } = [];
    public List<string> Definitions { get; set; } = [];
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(Notebook))]
internal partial class SettingsJsonContext : JsonSerializerContext;

public static class SettingsStore
{
    /// <summary>%APPDATA%/Trout-ulator, or TROUTULATOR_CONFIG_DIR when set (tests, portable use).</summary>
    public static string Directory { get; private set; } = Environment.GetEnvironmentVariable("TROUTULATOR_CONFIG_DIR") is { Length: > 0 } custom
        ? custom : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.FolderName);

    internal static void UseDirectory(string directory) => Directory = directory;

    public static AppSettings Load() => Read("settings.json", SettingsJsonContext.Default.AppSettings);
    public static void Save(AppSettings settings) => Write("settings.json", settings, SettingsJsonContext.Default.AppSettings);

    public static Notebook LoadNotebook()
    {
        var notebook = Read("history.json", SettingsJsonContext.Default.Notebook);
        notebook.Entries = [.. (notebook.Entries ?? []).Where(e => e is { Input: not null, Answer: not null })];
        notebook.Definitions ??= [];
        return notebook;
    }

    public static void Save(Notebook notebook) => Write("history.json", notebook, SettingsJsonContext.Default.Notebook);

    private static T Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) where T : new()
    {
        string path = Path.Combine(Directory, file);
        try { return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), type) ?? new() : new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    private static void Write<T>(string file, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            string path = Path.Combine(Directory, file), temporary = path + ".tmp";
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(value, type)); // never half a file
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // best effort
    }
}
