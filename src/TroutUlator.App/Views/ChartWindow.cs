using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using TroutUlator.App.Services;
using TroutUlator.Core;

namespace TroutUlator.App.Views;

/// <summary>
/// The graphs, in a window of their own: so the calculator never changes its layout. The formulas above them can be edited;
/// a formula that is not finished yet leaves the last picture as it was.
/// </summary>
public sealed class ChartWindow : Window
{
    private readonly Session _session;
    private readonly TextBox _formulas = new() { Classes = { "console" }, FontSize = 16, MaxLength = 20000 };
    private readonly TextBlock _status = new() { Classes = { "status" }, TextTrimming = TextTrimming.CharacterEllipsis };
    private bool _wrong, _drawing;

    internal ChartView View { get; } = new();
    internal TextBox Formulas => _formulas;
    internal string? Status => _status.Text;

    public ChartWindow(Session session, AppSettings settings)
    {
        _session = session;
        (Width, Height, MinWidth, MinHeight) = (settings.ChartWidth, settings.ChartHeight, 360, 280);
        using (var icon = AssetLoader.Open(new("avares://TroutUlator/Assets/app.ico"))) Icon = new(icon);
        this.Res(BackgroundProperty, "ChromeBrush");
        _formulas.Text = "sin(x)";

        var top = new Border { BorderThickness = new(0, 0, 0, 1), Padding = new(10, 7), Child = _formulas }.Res(Border.BackgroundProperty, "EditorBrush").Res(Border.BorderBrushProperty, "BorderSubtleBrush");
        var bottom = new Border { Height = 24, BorderThickness = new(0, 1, 0, 0), Child = _status }.Res(Border.BorderBrushProperty, "BorderSubtleBrush");
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Children = { top, bottom, View } };

        _formulas.TextChanged += (_, _) => { if (!_drawing) Read(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Opened += (_, _) => View.Focus();
        Closing += (_, _) => (settings.ChartWidth, settings.ChartHeight) = (Width, Height);
        BuildTexts();
    }

    public void BuildTexts()
    {
        Title = $"{Loc.T("Chart.Title")} — {AppInfo.Name}";
        _formulas.Watermark = Loc.T("Chart.Formulas");
        if (_wrong) Read(); else Say(Loc.T("Chart.Hint"), wrong: false);
    }

    private void Say(string text, bool wrong)
    {
        _wrong = wrong;
        _status.Text = text;
        _status.Res(TextBlock.ForegroundProperty, wrong ? "ErrorTextBrush" : "DimTextBrush");
    }

    public void Draw(Plot plot)
    {
        _drawing = true;
        _formulas.Text = string.Join(", ", plot.Curves.Select(c => c.Label));
        // TextChanged comes later, from the dispatcher; by then the text is known.
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _drawing = false, Avalonia.Threading.DispatcherPriority.Background);
        View.Show(plot, reset: true);
        Say(Loc.T("Chart.Hint"), wrong: false);
    }

    /// <summary>Draws what is written; also after a change of degrees and radians.</summary>
    public void Read()
    {
        try
        {
            View.Show(_session.ReadPlot(_formulas.Text ?? ""), reset: false);
            Say(Loc.T("Chart.Hint"), wrong: false);
        }
        catch (CalcException ex) { Say(Answers.Error(ex), wrong: true); }
    }
}
