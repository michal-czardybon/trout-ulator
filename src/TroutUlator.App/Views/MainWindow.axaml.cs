using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using TroutUlator.App.Services;
using TroutUlator.Core;

namespace TroutUlator.App.Views;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Notebook _notebook;
    private readonly Session _session = new();
    private ChartWindow? _chart;
    private int _recalled; // the place in the history of the line brought back; the count of entries: none
    private string _draft = ""; // what was being written before that
    private bool _recalling;

    /// <summary>For the designer and the XAML loader.</summary>
    public MainWindow() : this(new()) { }

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        _notebook = SettingsStore.LoadNotebook();
        InitializeComponent();
        Width = settings.WindowWidth;
        Height = settings.WindowHeight;
        Topmost = settings.OnTop;
        if (settings is { WindowX: { } x, WindowY: { } y } && Screens.All.Any(s => s.WorkingArea.Contains(new PixelPoint(x + 60, y + 10))))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new(x, y);
        }
        _session.Degrees = settings.Degrees;
        _session.Load(_notebook.Definitions);
        (settings.Degrees ? DegreesOption : RadiansOption).IsChecked = true;
        DegreesOption.IsCheckedChanged += (_, _) => SetDegrees(DegreesOption.IsChecked == true);

        Keys.Typed += Write;
        Keys.Pressed += key =>
        {
            switch (key)
            {
                case "clear": ClearLine(); break;
                case "back": Backspace(); break;
                case "sign": ChangeSign(); break;
                case "enter": Calculate(); break;
            }
            Line.Focus();
        };
        ClearButton.Click += (_, _) => ClearHistory();
        HelpButton.Click += (_, _) => _ = Dialogs.Functions(this);
        Line.TextChanged += (_, _) =>
        {
            if (!_recalling) _recalled = _notebook.Entries.Count;
            ShowPreview();
        };
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        Line.AddHandler(TextInputEvent, OnText, RoutingStrategies.Tunnel);
        Console.PointerReleased += (_, _) => Line.Focus();
        Activated += (_, _) => Line.Focus();
        Opened += (_, _) => { Line.Focus(); ScrollDown(); };
        Closing += (_, _) => Save();
        BuildTexts();
        foreach (var entry in _notebook.Entries) History.Children.Add(Row(entry));
        _recalled = _notebook.Entries.Count;
        HistoryChanged();
    }

    /// <summary>Everything with words in it; called again when the language changes.</summary>
    private void BuildTexts()
    {
        BuildMenu();
        ClearButton.Content = Loc.T("Menu.Edit.ClearHistory");
        ToolTip.SetTip(ClearButton, "Ctrl+L");
        ToolTip.SetTip(HelpButton, Loc.T("Menu.Help.Functions") + " (F1)");
        RadiansOption.Content = Loc.T("Calc.Radians");
        DegreesOption.Content = Loc.T("Calc.Degrees");
        EmptyText.Text = Loc.T("Calc.Empty");
        ShowPreview();
        _chart?.BuildTexts();
    }

    public void ReportError(Exception ex) => _ = Dialogs.Info(this, AppInfo.Name, Loc.T("Error.Crash", ex.Message, ErrorLog.FilePath));

    private void Save()
    {
        if (WindowState is WindowState.Normal)
        {
            (_settings.WindowWidth, _settings.WindowHeight) = (Width, Height);
            (_settings.WindowX, _settings.WindowY) = (Position.X, Position.Y);
        }
        _notebook.Definitions = [.. _session.Save()];
        SettingsStore.Save(_settings);
        SettingsStore.Save(_notebook);
    }

    // ---------------------------------------------------------------- the menu

    private void BuildMenu()
    {
        static MenuItem Menu(string key, params Control[] items)
        {
            var menu = new MenuItem { Header = Loc.T(key) };
            foreach (var i in items) menu.Items.Add(i);
            return menu;
        }
        static MenuItem Choice(string header, bool on, Action run, bool radio = true)
        {
            var item = new MenuItem { Header = header, ToggleType = radio ? MenuItemToggleType.Radio : MenuItemToggleType.CheckBox, IsChecked = on };
            item.Click += (_, _) => run();
            return item;
        }
        MenuItem Theme(string key, AppTheme theme) => Choice(Loc.T(key), _settings.Theme == theme, () =>
        {
            _settings.Theme = theme;
            App.ApplyTheme(theme);
            BuildMenu();
        });
        var languages = Menu("Menu.View.Language", [.. Loc.Languages.Select(l => Choice(l.Name, Loc.Language == l.Code, () =>
        {
            _settings.Language = l.Code;
            Loc.Load(l.Code);
            BuildTexts();
        }))]);
        languages.SetValue(AccessKeys.NoneProperty, true);

        MainMenu.Items.Clear();
        MainMenu.Items.Add(Menu("Menu.Edit",
            Item("Menu.Edit.CopyResult", () => _ = CopyResultAsync(), "Ctrl+Shift+C"),
            Item("Menu.Edit.Paste", () => { Line.Focus(); Line.Paste(); }, "Ctrl+V"),
            new Separator(),
            Item("Menu.Edit.ClearLine", ClearLine, "Escape"),
            Item("Menu.Edit.ClearHistory", ClearHistory, "Ctrl+L"),
            Item("Menu.Edit.Forget", () => { _session.Forget(); ShowPreview(); })));
        MainMenu.Items.Add(Menu("Menu.View",
            Item("Menu.View.Chart", () => OpenChart(null), "F4"),
            new Separator(),
            Choice(Loc.T("Menu.View.OnTop"), _settings.OnTop, () => { Topmost = _settings.OnTop = !_settings.OnTop; BuildMenu(); }, radio: false),
            Menu("Menu.View.Theme", Theme("Theme.Dark", AppTheme.Dark), Theme("Theme.Light", AppTheme.Light), Theme("Theme.System", AppTheme.System)),
            languages));
        MainMenu.Items.Add(Menu("Menu.Help",
            Item("Menu.Help.Functions", () => _ = Dialogs.Functions(this), "F1"),
            Item("Menu.Help.About", () => _ = Dialogs.About(this))));
        AccessKeys.MarkItems(MainMenu);
    }

    private static MenuItem Item(string key, Action run, string? gesture = null)
    {
        var item = new MenuItem { Header = Loc.T(key) };
        if (gesture is not null) item.InputGesture = Shortcuts.ForSystem(KeyGesture.Parse(gesture)); // shown only: OnKey runs them
        item.Click += (_, _) => run();
        return item;
    }

    // ---------------------------------------------------------------- the keyboard

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (MainMenu.IsOpen) return;
        bool command = e.KeyModifiers == Shortcuts.Command, none = e.KeyModifiers == KeyModifiers.None;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Enter when none: Calculate(); break;
            case Key.Escape when none: ClearLine(); break;
            case Key.Up when none: Recall(-1); break;
            case Key.Down when none: Recall(1); break;
            case Key.PageUp when none: HistoryScroll.PageUp(); break;
            case Key.PageDown when none: HistoryScroll.PageDown(); break;
            case Key.F1: _ = Dialogs.Functions(this); break;
            case Key.F4 when none: OpenChart(null); break;
            case Key.L when command: ClearHistory(); break;
            case Key.C when command && Line.SelectionStart == Line.SelectionEnd: _ = CopyResultAsync(); break;
            case Key.C when e.KeyModifiers == (Shortcuts.Command | KeyModifiers.Shift): _ = CopyResultAsync(); break;
            case Key.Decimal when none: Write("."); break; // a comma on many keyboards
            default: e.Handled = false; break;
        }
    }

    private void OnText(object? sender, TextInputEventArgs e)
    {
        if (e.Text is not { Length: 1 } text || !Continues(text)) return;
        e.Handled = true;
        Write(text);
    }

    /// <summary>An operator at the beginning of a line goes on with the last answer, as on every calculator.</summary>
    private bool Continues(string text) => string.IsNullOrEmpty(Line.Text) && _session.Answer is not null && "+-−*/×÷·^%!".Contains(text[0]);

    // ---------------------------------------------------------------- the line

    /// <summary>Writes at the cursor; a function takes the selected text into its brackets.</summary>
    internal void Write(string text)
    {
        if (Continues(text)) text = "ans" + text;
        string line = Line.Text ?? "";
        int from = Math.Min(Line.SelectionStart, Line.SelectionEnd), to = Math.Max(Line.SelectionStart, Line.SelectionEnd);
        if (text.Length > 1 && text[^1] == '(' && to > from) text += line[from..to] + ")";
        Line.Text = line[..from] + text + line[to..];
        Place(from + text.Length);
        Line.Focus();
    }

    private void Place(int caret)
    {
        Line.SelectionStart = Line.SelectionEnd = caret;
        Line.CaretIndex = caret;
    }

    private void Backspace()
    {
        string line = Line.Text ?? "";
        int from = Math.Min(Line.SelectionStart, Line.SelectionEnd), to = Math.Max(Line.SelectionStart, Line.SelectionEnd);
        if (from == to && from > 0) from--;
        Line.Text = line[..from] + line[to..];
        Place(from);
    }

    private void ChangeSign()
    {
        string line = (Line.Text ?? "").Trim();
        if (line.Length == 0) line = _session.Answer is null ? "-" : "-ans";
        else if (line.StartsWith("-(") && line.EndsWith(')') && Closes(line) == line.Length - 1) line = line[2..^1];
        else if (line[0] == '-' && line.AsSpan(1).IndexOfAnyExcept("0123456789.") < 0) line = line[1..];
        else line = line.AsSpan().IndexOfAnyExcept("0123456789.") < 0 ? "-" + line : $"-({line})";
        Line.Text = line;
        Place(line.Length);

        static int Closes(string s) // the bracket opened at 1
        {
            int depth = 0;
            for (int i = 1; i < s.Length; i++)
            {
                if (s[i] == '(') depth++;
                if (s[i] == ')' && --depth == 0) return i;
            }
            return -1;
        }
    }

    private void ClearLine()
    {
        Line.Text = "";
        Line.Focus();
        ShowPreview();
    }

    private void Recall(int step)
    {
        int place = Math.Clamp(_recalled + step, 0, _notebook.Entries.Count);
        if (place == _recalled) return;
        if (_recalled == _notebook.Entries.Count) _draft = Line.Text ?? "";
        _recalled = place;
        _recalling = true;
        Line.Text = place == _notebook.Entries.Count ? _draft : _notebook.Entries[place].Input;
        Place(Line.Text.Length);
        ShowPreview();
        // TextChanged comes later, from the dispatcher.
        Dispatcher.UIThread.Post(() => _recalling = false, DispatcherPriority.Background);
    }

    /// <summary>The result while the line is typed. What is wrong is said only after Enter: an unfinished line is always wrong.</summary>
    private void ShowPreview()
    {
        string text = "", line = Line.Text ?? "";
        if (line.Trim().Length > 0 && !line.Contains("solve(", StringComparison.OrdinalIgnoreCase) && !line.Contains("plot(", StringComparison.OrdinalIgnoreCase))
        {
            _session.Limit = TimeSpan.FromMilliseconds(60);
            try
            {
                var result = _session.Run(line, keep: false);
                var entry = Answers.Entry(line, result);
                text = "= " + string.Join("   ", entry.Answer.Select(p => p.Text));
                if (entry.Answer[0].Text.Contains('=')) text = text[2..];
                if (result.IsRandom) text = "= ?"; // drawn only at Enter: the number shown here would not be the one that comes
            }
            catch (CalcException) { }
        }
        Preview.Text = text;
        Preview.Res(TextBlock.ForegroundProperty, "DimTextBrush");
    }

    internal void Calculate()
    {
        string line = (Line.Text ?? "").Trim();
        if (line.Length == 0) return;
        _session.Limit = TimeSpan.FromSeconds(3);
        try
        {
            var result = _session.Run(line);
            Append(Answers.Entry(line, result));
            Line.Text = "";
            _recalled = _notebook.Entries.Count;
            if (result.Plot is { } plot) OpenChart(plot);
        }
        catch (CalcException ex)
        {
            Preview.Text = Answers.Error(ex);
            Preview.Res(TextBlock.ForegroundProperty, "ErrorTextBrush");
            if (ex.Position is { } at) Place(Math.Min(at + (Line.Text!.Length - Line.Text.TrimStart().Length), Line.Text.Length));
        }
    }

    private void SetDegrees(bool degrees)
    {
        _settings.Degrees = _session.Degrees = degrees;
        ShowPreview();
        _chart?.Read();
        Line.Focus();
    }

    // ---------------------------------------------------------------- the history

    private void Append(Entry entry)
    {
        _notebook.Entries.Add(entry);
        History.Children.Add(Row(entry));
        while (_notebook.Entries.Count > Notebook.MaxEntries)
        {
            _notebook.Entries.RemoveAt(0);
            History.Children.RemoveAt(0);
        }
        HistoryChanged();
        ScrollDown();
    }

    private void HistoryChanged() => EmptyText.IsVisible = _notebook.Entries.Count == 0;

    private void ScrollDown() => Dispatcher.UIThread.Post(HistoryScroll.ScrollToEnd, DispatcherPriority.Background);

    private void ClearHistory()
    {
        _notebook.Entries.Clear();
        History.Children.Clear();
        _recalled = 0;
        HistoryChanged();
    }

    private StackPanel Row(Entry entry)
    {
        Border Part(string text, double size, string color, Action click)
        {
            var part = new Border { Child = new TextBlock { Text = text, FontFamily = Dialogs.Mono, FontSize = size, TextWrapping = TextWrapping.Wrap }.Res(TextBlock.ForegroundProperty, color) };
            part.Classes.Add("entry");
            part.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) click(); };
            return part;
        }
        var answer = new WrapPanel();
        bool chart = entry.Answer.Any(p => p.Insert.Length == 0);
        foreach (var piece in entry.Answer)
            answer.Children.Add(Part(piece.Text, 17, chart ? "AccentTextBrush" : "SystemControlForegroundBaseHighBrush", () =>
            {
                if (!chart) { Write(piece.Insert); return; }
                try { OpenChart(_session.Run(entry.Input, keep: false).Plot); }
                catch (CalcException ex) { Preview.Text = Answers.Error(ex); Preview.Res(TextBlock.ForegroundProperty, "ErrorTextBrush"); }
            }));
        foreach (var part in answer.Children.SkipLast(1)) part.Margin = new Thickness(0, 0, 14, 0);
        var row = new StackPanel { Children = { Part(entry.Input, 14, "DimTextBrush", () => Write(entry.Input)), answer } };
        foreach (var child in row.Children) child.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        if (entry.Note.Length > 0) row.Children.Add(new TextBlock { Text = entry.Note, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 0) }.Res(TextBlock.ForegroundProperty, "DimTextBrush"));
        row.ContextMenu = new ContextMenu();
        row.ContextMenu.Opening += (_, _) =>
        {
            row.ContextMenu.Items.Clear(); // in the language of now
            if (!chart) row.ContextMenu.Items.Add(Item("Menu.Edit.CopyResult", () => _ = CopyAsync(Text(entry))));
            row.ContextMenu.Items.Add(Item("History.CopyFormula", () => _ = CopyAsync(entry.Input)));
            row.ContextMenu.Items.Add(Item("History.Remove", () =>
            {
                int at = History.Children.IndexOf(row);
                if (at < 0) return;
                History.Children.RemoveAt(at);
                _notebook.Entries.RemoveAt(at);
                _recalled = _notebook.Entries.Count;
                HistoryChanged();
            }));
        };
        return row;
    }

    private static string Text(Entry entry) => entry.Answer is [var only] && !only.Insert.EndsWith('(') && only.Insert.Length > 0 ? (only.Value ?? only.Insert) : string.Join("; ", entry.Answer.Select(p => p.Text));

    private Task CopyResultAsync() => _notebook.Entries.LastOrDefault(e => e.Answer.All(p => p.Insert.Length > 0)) is { } last ? CopyAsync(Text(last)) : Task.CompletedTask;

    private async Task CopyAsync(string text)
    {
        if (Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
    }

    // ---------------------------------------------------------------- the chart

    internal ChartWindow? Chart => _chart;

    private void OpenChart(Plot? plot)
    {
        if (_chart is null)
        {
            _chart = new ChartWindow(_session, _settings);
            _chart.Closed += (_, _) => _chart = null;
            if (plot is null) _chart.Read(); else _chart.Draw(plot);
            _chart.Show(this);
        }
        else if (plot is not null) _chart.Draw(plot);
        _chart.Activate();
    }
}
