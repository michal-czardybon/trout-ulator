using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Styling;
using Avalonia.Threading;
using TroutUlator.App.Services;
using TroutUlator.App.Views;
using TroutUlator.Core;

namespace TroutUlator.Tests;

public class AppTests
{
    private static MainWindow Open(AppSettings? settings = null, bool fresh = true)
    {
        if (fresh) SettingsStore.UseDirectory(TestDirs.New());
        Loc.Load("pl");
        var window = new MainWindow(settings ?? new AppSettings());
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static TextBox LineOf(MainWindow w) => w.FindControl<TextBox>("Line")!;
    private static string Preview(MainWindow w) => w.FindControl<TextBlock>("Preview")!.Text ?? "";
    private static StackPanel History(MainWindow w) => w.FindControl<StackPanel>("History")!;

    private static string Last(MainWindow w) => string.Join("|", ((StackPanel)History(w).Children[^1]).GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));

    private static void Type(Window w, string text)
    {
        foreach (char c in text) w.KeyTextInput(c.ToString());
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window w, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        w.KeyPress(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Click(MainWindow w, string label)
    {
        var key = w.FindControl<Keypad>("Keys")!.Children.OfType<Button>().Single(b => (string)b.Content! == label);
        var at = key.TranslatePoint(new(key.Bounds.Width / 2, key.Bounds.Height / 2), w)!.Value;
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Saves a picture of a window when TROUTULATOR_SHOTS names a folder.</summary>
    private static void Shot(TopLevel w, string name)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var frame = w.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("TROUTULATOR_SHOTS") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        frame.Save(Path.Combine(folder, name + ".png"));
    }

    [AvaloniaFact]
    public void TypingShowsTheResultAndEnterKeepsIt()
    {
        var w = Open();
        Type(w, "2+2*2");
        Assert.Equal("= 6", Preview(w));
        Press(w, Key.Enter);
        Assert.Equal("2+2*2|6", Last(w));
        Assert.Equal("", LineOf(w).Text);
        Type(w, "*7"); // goes on with the answer
        Assert.Equal("ans*7", LineOf(w).Text);
        Press(w, Key.Enter);
        Assert.Equal("ans*7|42", Last(w));
    }

    [AvaloniaFact]
    public void KeysWriteIntoTheLine()
    {
        var w = Open();
        foreach (string k in new[] { "√", "1", "6", ")", "+", "3", "x²", "=" }) Click(w, k);
        Assert.Equal("sqrt(16)+3^2|13", Last(w));
        foreach (string k in new[] { "1/x", "=" }) Click(w, k);
        Assert.StartsWith("ans^-1|0.0769230769230769|= 1/13", Last(w));
        foreach (string k in new[] { "5", "±", "⌫", "2", "EXP", "3" }) Click(w, k);
        Assert.Equal("-2E3", LineOf(w).Text);
        Click(w, "C");
        Assert.Equal("", LineOf(w).Text);
        Type(w, "1+2");
        Click(w, "±");
        Assert.Equal("-(1+2)", LineOf(w).Text);
        Click(w, "±");
        Assert.Equal("1+2", LineOf(w).Text);
        LineOf(w).SelectAll();
        Click(w, "sin");
        Assert.Equal("sin(1+2)", LineOf(w).Text);
    }

    /// <summary>Everything a key writes is understood: no key leads to an unknown name.</summary>
    [AvaloniaFact]
    public void EveryKeyWritesSomethingTheCalculatorKnows()
    {
        foreach (var (_, action, _, _) in Keypad.Keys)
        {
            if (action[0] == '!' && action.Length > 1) continue;
            if (action.Length > 1 && action.EndsWith('(')) Assert.True(Functions.Exists(action[..^1]), action);
        }
        Assert.Equal(55, Keypad.Keys.Length);
    }

    /// <summary>The preview must not show a number that Enter then changes.</summary>
    [AvaloniaFact]
    public void ARandomNumberIsDrawnOnlyAtEnter()
    {
        var w = Open();
        Type(w, "random(1, 6)");
        Assert.Equal("= ?", Preview(w));
        Press(w, Key.Enter);
        Assert.Matches(@"^random\(1, 6\)\|[1-6]$", Last(w));
    }

    [AvaloniaFact]
    public void TheQuestionMarkInTheCornerShowsWhatCanBeTyped()
    {
        var w = Open();
        var button = w.FindControl<Button>("HelpButton")!;
        var at = button.TranslatePoint(new(10, 10), w)!.Value;
        Assert.InRange(at.X, w.Width - 30, w.Width);
        Assert.InRange(at.Y, 0, 30);
        Window? help = null;
        void Seen(Window d) => help = d;
        Dialogs.DialogOpened += Seen;
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Dialogs.DialogOpened -= Seen;
        Assert.Equal(Loc.T("Menu.Help.Functions"), help?.Title);
        help!.Close();
    }

    [AvaloniaFact]
    public void TheButtonAboveTheKeypadClearsTheHistory()
    {
        var w = Open();
        Type(w, "a = 5");
        Press(w, Key.Enter);
        Type(w, "a + 1");
        var history = w.FindControl<StackPanel>("History")!;
        Assert.Single(history.Children);
        var button = w.FindControl<Button>("ClearButton")!;
        Assert.Equal(Loc.T("Menu.Edit.ClearHistory"), button.Content);
        var at = button.TranslatePoint(new(button.Bounds.Width / 2, button.Bounds.Height / 2), w)!.Value;
        w.MouseDown(at, MouseButton.Left);
        w.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(history.Children);
        Assert.Equal("= 6", Preview(w)); // the line being written and the variables stay
    }

    [AvaloniaFact]
    public void TheNumericKeypadWritesAPointNotAComma()
    {
        var w = Open();
        Type(w, "1");
        Press(w, Key.Decimal);
        Type(w, "5");
        Assert.Equal("1.5", LineOf(w).Text);
    }

    [AvaloniaFact]
    public void ArrowsBringLinesBack()
    {
        var w = Open();
        foreach (string s in new[] { "1+1", "2+2" }) { Type(w, s); Press(w, Key.Enter); }
        Type(w, "9");
        Press(w, Key.Up);
        Assert.Equal("2+2", LineOf(w).Text);
        Press(w, Key.Up);
        Press(w, Key.Up);
        Assert.Equal("1+1", LineOf(w).Text);
        Press(w, Key.Down);
        Press(w, Key.Down);
        Assert.Equal("9", LineOf(w).Text);
    }

    [AvaloniaFact]
    public void AnErrorKeepsTheLine()
    {
        var w = Open();
        Type(w, "1/0");
        Assert.Equal("", Preview(w));
        Press(w, Key.Enter);
        Assert.Equal("1/0", LineOf(w).Text);
        Assert.Equal("Dzielenie przez zero", Preview(w));
        Assert.Empty(History(w).Children);
        Type(w, "1"); // 1/01
        Assert.Equal("= 1", Preview(w));
    }

    [AvaloniaFact]
    public void TheHistoryAndTheUsersNamesComeBack()
    {
        var w = Open();
        foreach (string s in new[] { "a = 1/3", "f(x) = a*x", "solve(x^2=2)", "e^x=5" }) { Type(w, s); Press(w, Key.Enter); }
        Assert.Equal(["solve(x^2=2)", "x = -1.4142135623731", "x = 1.4142135623731"], ((StackPanel)History(w).Children[2]).GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text));
        w.Close();
        w = Open(fresh: false);
        Assert.Equal(4, History(w).Children.Count);
        Type(w, "f(9)");
        Assert.Equal("= 3", Preview(w));
        Press(w, Key.L, RawInputModifiers.Control);
        Assert.Empty(History(w).Children);
        Press(w, Key.Up);
        Assert.Equal("f(9)", LineOf(w).Text);
    }

    [AvaloniaFact]
    public void DegreesChangeTheResult()
    {
        var w = Open();
        Type(w, "sin(30)");
        Assert.StartsWith("= -0.988", Preview(w));
        w.FindControl<RadioButton>("DegreesOption")!.IsChecked = true;
        Assert.StartsWith("= 0.5", Preview(w));
    }

    /// <summary>The layout does not depend on the size of the window: the keys stay where they are, only the console grows.</summary>
    [AvaloniaFact]
    public void TheKeypadKeepsItsLayout()
    {
        var w = Open();
        var keys = w.FindControl<Keypad>("Keys")!;
        double height = keys.Bounds.Height;
        (w.Width, w.Height) = (1400, 1000);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(height, keys.Bounds.Height);
        Assert.Equal(1000, keys.TranslatePoint(new(0, keys.Bounds.Height), w)!.Value.Y + 4, 1.0);
    }

    [AvaloniaFact]
    public void AChartOpensAndFollowsItsFormulas()
    {
        var w = Open();
        Type(w, "plot(sin(x), x^2/10, -5, 5)");
        Press(w, Key.Enter);
        var chart = w.Chart!;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("sin(x), x^2/10", chart.Formulas.Text);
        Assert.Equal((-5, 10), (chart.View.Range.X, chart.View.Range.Width));
        Shot(chart, "chart-2");
        Assert.Equal(2, chart.View.Lines.Length);
        chart.Formulas.Text = "tan(x), 1/x, sqrt(x), floor(x)";
        Dispatcher.UIThread.RunJobs();
        Shot(chart, "chart-4");
        Assert.Equal(4, chart.View.Lines.Length);
        Assert.True(chart.View.Lines[0]!.Count >= 4); // broken at the poles
        Assert.Equal(2, chart.View.Lines[1]!.Count);
        Assert.Single(chart.View.Lines[2]!);
        Assert.Equal(10, chart.View.Lines[3]!.Count, 1.0);
        chart.Formulas.Text = "tan(x), 1/";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Loc.T("Error.UnexpectedEnd"), chart.Status);
        Assert.Equal(4, chart.View.Lines.Length); // the last picture stays
        double width = chart.View.Range.Width;
        chart.MouseWheel(new(300, 300), new(0, 1));
        Assert.Equal(width / 1.2, chart.View.Range.Width, 9);
        chart.MouseMove(new(420, 300));
        Shot(chart, "chart-hover");
        w.Close();
    }

    /// <summary>A function that adds up an integral for each point must not stop the window.</summary>
    [AvaloniaFact]
    public void ASlowFunctionIsDrawnWithFewerPoints()
    {
        var w = Open();
        Type(w, "plot(integral(sin(t^2)/t, t, 1, x), -20, 20)");
        Press(w, Key.Enter);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Shot(w.Chart!, "chart-slow");
        Assert.True(watch.ElapsedMilliseconds < 5000, $"{watch.ElapsedMilliseconds} ms");
        w.Close();
    }

    [AvaloniaTheory]
    [InlineData("pl", true)]
    [InlineData("en", false)]
    [InlineData("isv-Cyrl", true)]
    public async Task PicturesOfTheWindows(string language, bool dark)
    {
        var w = Open();
        Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Loc.Load(language);
        Shot(w, $"empty-{language}");
        w.Close();
        SettingsStore.UseDirectory(TestDirs.New());
        w = new MainWindow(new AppSettings { Language = language });
        w.Show();
        foreach (string s in new[] { "2+2*2", "1/3+1/4", "sin(pi/6)", "g = 9.81", "f(x) = x^2*e^(-x)", "diff(f(x))", "integral(f(x))", "x^2 - x = 1", "solve(cos(x) = x/5)", "plot(f(x))" })
        {
            Type(w, s);
            Press(w, Key.Enter);
        }
        w.Chart!.Close();
        LineOf(w).Focus();
        Type(w, "f(2)*g");
        Assert.StartsWith("= 5.31", Preview(w));
        Shot(w, $"main-{language}");
        Window? help = null;
        void Seen(Window d) => help = d;
        Dialogs.DialogOpened += Seen;
        var shown = Dialogs.Functions(w);
        Dispatcher.UIThread.RunJobs();
        Shot(help!, $"help-{language}");
        help!.Close();
        shown = Dialogs.About(w);
        Dispatcher.UIThread.RunJobs();
        Shot(help!, $"about-{language}");
        help!.Close();
        Dialogs.DialogOpened -= Seen;
        await shown;
        w.Close();
    }
}
