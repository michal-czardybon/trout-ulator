using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TroutUlator.App.Services;

namespace TroutUlator.App.Views;

/// <summary>Small modal dialogs built in code.</summary>
public static class Dialogs
{
    public const string Mono = "Consolas, Menlo, DejaVu Sans Mono, monospace";

    private static Button Ok(Window dialog)
    {
        var ok = new Button { Content = Loc.T("Button.Ok"), MinWidth = 80, IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, HorizontalContentAlignment = HorizontalAlignment.Center };
        ok.Classes.Add("accent");
        ok.Click += (_, _) => dialog.Close();
        return ok;
    }

    public static Task Info(Window owner, string title, string message)
    {
        var dialog = CreateWindow(title);
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 18,
            Children = { new SelectableTextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 }, Ok(dialog) },
        };
        return dialog.ShowDialog(owner);
    }

    /// <summary>The name, the version and the icon, big enough to be looked at.</summary>
    public static Task About(Window owner)
    {
        var dialog = CreateWindow(Loc.T("Menu.Help.About"));
        using var stream = AssetLoader.Open(new("avares://TroutUlator/Assets/app-256.png"));
        var icon = new Image { Source = new Bitmap(stream), Width = 192, Height = 192 };
        RenderOptions.SetBitmapInterpolationMode(icon, BitmapInterpolationMode.HighQuality);
        var text = new SelectableTextBlock { Text = Loc.T("About.Text", AppInfo.Version) + "\n\n© Michał Czardybon", TextWrapping = TextWrapping.Wrap, MaxWidth = 320, VerticalAlignment = VerticalAlignment.Center };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20), Spacing = 18,
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Children = { icon, text } }, Ok(dialog) },
        };
        return dialog.ShowDialog(owner);
    }

    /// <summary>What can be written, and what it means. The left column is the same in every language.</summary>
    internal static readonly (string Syntax, string Key)[] Help =
    [
        ("+  -  *  /  ^  ( )\npower(x, n)", "Help.Operators"), ("2pi   3(x+1)", "Help.Implicit"), ("5!", "Help.Factorial"), ("200 + 10%", "Help.Percent"), ("10 mod 3", "Help.Mod"),
        ("pi  tau  e  inf", "Help.Constants"), ("sin cos tan cot sec csc\nasin acos atan atan2", "Help.Trig"), ("30deg   30°", "Help.Degree"), ("sinh cosh tanh\nasinh acosh atanh", "Help.Hyperbolic"),
        ("exp(x)  ln(x)\nlog(x)  log(x, b)", "Help.Logs"), ("sqrt(x)  cbrt(x)\nroot(x, n)", "Help.Roots"), ("abs sign floor ceil\nround(x, n)", "Help.Rounding"),
        ("min  max  gcd  lcm", "Help.Whole"), ("average(2, 3, 7)\navg(2, 3, 7)", "Help.Average"), ("random()  rnd()\nrandom(1, 6)", "Help.Random"), ("ncr(n, k)  npr(n, k)", "Help.Combinations"), ("ans", "Help.Answer"), ("a = 5", "Help.Variable"), ("f(x) = a*x^2", "Help.Function"),
        ("if(x < 0, -x, x)", "Help.If"), ("<  <=  >  >=  =  <>\nand  or  not", "Help.Compare"), ("x^2 = 4", "Help.Equation"), ("solve(cos(x)=x, 0, 9)", "Help.Solve"), ("diff(x^3)\ndiff(x^3, x, 2)", "Help.Derivative"), ("diff(x^3, x=2)", "Help.DerivativeAt"),
        ("integral(x^2)", "Help.Integral"), ("integral(x^2, 0, 1)", "Help.IntegralLimits"), ("plot(sin(x), x/2)\nplot(x^2, -3, 3)", "Help.Plot"),
        ("↑  ↓", "Help.Recall"), ("Esc", "Help.Clear"), ("Ctrl+C", "Help.Copy"),
    ];

    public static Task Functions(Window owner)
    {
        var dialog = CreateWindow(Loc.T("Menu.Help.Functions"));
        var grid = new Grid { ColumnDefinitions = new("Auto,24,*"), Margin = new Thickness(0, 0, 20, 0) };
        for (int i = 0; i < Help.Length; i++)
        {
            grid.RowDefinitions.Add(new(GridLength.Auto));
            var syntax = new SelectableTextBlock { Text = Help[i].Syntax, FontFamily = Mono, FontSize = 13, Margin = new Thickness(0, 3) }.Res(TextBlock.ForegroundProperty, "AccentTextBrush");
            var text = new TextBlock { Text = Loc.T(Help[i].Key), FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3) };
            Grid.SetRow(syntax, i);
            Grid.SetRow(text, i);
            Grid.SetColumn(text, 2);
            grid.Children.Add(syntax);
            grid.Children.Add(text);
        }
        dialog.Content = new StackPanel { Margin = new Thickness(20), Spacing = 18, Children = { new ScrollViewer { Content = grid, MaxHeight = 560, Width = 580 }, Ok(dialog) } };
        return dialog.ShowDialog(owner);
    }

    /// <summary>Raised when a dialog has opened (tests answer it).</summary>
    internal static event Action<Window>? DialogOpened;

    private static Window CreateWindow(string title)
    {
        var window = new Window
        {
            Title = title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, MinWidth = 320,
        }.Res(Window.BackgroundProperty, "ChromeBrush");
        window.Topmost = false;
        window.Opened += (_, _) => DialogOpened?.Invoke(window);
        window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
        return window;
    }
}
