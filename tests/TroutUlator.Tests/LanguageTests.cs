using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TroutUlator.App.Services;

namespace TroutUlator.Tests;

public class LanguageTests
{
    private static string Repository([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
    private static string FileOf(string code) => Path.Combine(Repository(), "src", "TroutUlator.App", "Lang", code + ".json");
    private static Dictionary<string, string> Read(string code) => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FileOf(code)))!;

    public static TheoryData<string> Codes => [.. Loc.Languages.Select(l => l.Code)];

    [Theory, MemberData(nameof(Codes))]
    public void EveryLanguageHasTheSameKeysAndPlaceholders(string code)
    {
        static string Holes(string s) => string.Join(" ", Regex.Matches(s, @"\{[^}]*\}").Select(m => m.Value).Order());
        var (pl, own) = (Read("pl"), Read(code));
        Assert.Equal(pl.Keys.Order(), own.Keys.Order());
        Assert.All(pl, p => Assert.Equal(Holes(p.Value), Holes(own[p.Key])));
        Assert.All(own, p => Assert.DoesNotContain("Eel", p.Value));
    }

    /// <summary>A key written in the code with no text would be shown to the user as it is.</summary>
    [Fact]
    public void EveryKeyInTheCodeHasAText()
    {
        var pl = Read("pl");
        var groups = pl.Keys.Select(k => k[..k.IndexOf('.')]).Distinct();
        var key = new Regex($"\"((?:{string.Join("|", groups)})\\.[A-Za-z0-9.]*[A-Za-z0-9])\"");
        var used = Directory.EnumerateFiles(Path.Combine(Repository(), "src", "TroutUlator.App"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).SelectMany(f => key.Matches(File.ReadAllText(f))).Select(m => m.Groups[1].Value).ToHashSet();
        Assert.True(used.Count > 50);
        Assert.Empty(used.Except(pl.Keys));
    }

    /// <summary>The texts of errors are found by name, which the test above does not see.</summary>
    [Fact]
    public void EveryErrorHasAText() => Assert.All(Enum.GetNames<TroutUlator.Core.CalcError>(), n => Assert.Contains("Error." + n, Read("pl").Keys));

    // The checkers of the translator skills find unknown words and misspellings. Skipped where they are not installed.
    [Theory]
    [InlineData("isv", "isv-translator", "isv.py")]
    [InlineData("neolatino", "neolatino-translator", "neo.py")]
    [InlineData("folkspraak", "folkspraak-translator", "folk.py")]
    public async Task TranslationPassesItsChecker(string code, string skill, string script)
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "skills", skill, "scripts", script);
        if (!File.Exists(path)) return;
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "py" : "python3") { RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, CreateNoWindow = true };
        foreach (string a in new[] { "-X", "utf8", path, "check", "--file", FileOf(code), "--allow", Path.Combine(Repository(), "tools", code + "-allow.txt") }) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        string output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.True(process.ExitCode == 0, output + await errors);
    }
}
