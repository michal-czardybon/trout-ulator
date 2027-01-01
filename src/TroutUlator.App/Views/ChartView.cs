using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using TroutUlator.Core;

namespace TroutUlator.App.Views;

/// <summary>Graphs of functions: dragged to move, the wheel zooms, a double click goes back; the values under the pointer are in the legend.</summary>
public sealed class ChartView : Control
{
    // Fixed order, so that neighbours differ also for the colour-blind; a curve keeps its colour when another is added after it.
    private static readonly string[] Light = ["#257DE0", "#F47230", "#00B894", "#F2A600", "#EE7FAC", "#008A17", "#6A4CE2", "#EC4647"];
    private static readonly string[] Dark = ["#338CED", "#E76624", "#00A888", "#D28E05", "#E24D8B", "#0AAC23", "#9887EF", "#EB6263"];

    private Plot? _plot;
    private Rect _view = new(-10, -1, 20, 2), _home; // in the units of the functions; Y is the lower edge
    private List<List<Point>>?[] _lines = []; // in pixels, for _linesFor
    private (Rect View, Size Size) _linesFor;
    private Point? _pointer, _dragged;

    public ChartView()
    {
        ClipToBounds = true;
        Focusable = true;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    internal Rect Range => _view;
    internal List<List<Point>>?[] Lines => _lines;

    public void Show(Plot plot, bool reset)
    {
        bool other = _plot is null || reset || plot.Range is not null && plot.Range != _plot.Range || plot.Usual != _plot.Usual;
        _plot = plot;
        _lines = [];
        if (other)
        {
            var (from, to) = plot.Range ?? plot.Usual;
            var (low, high) = Heights(from, to);
            _home = _view = new(from, low, to - from, high - low);
        }
        InvalidateVisual();
    }

    /// <summary>The part of the heights worth showing: poles do not press the rest flat.</summary>
    private (double, double) Heights(double from, double to)
    {
        var watch = Stopwatch.StartNew();
        var all = new List<double>();
        foreach (var curve in _plot!.Curves)
        {
            for (int i = 0; i <= 400 && watch.ElapsedMilliseconds < 400; i++)
                if (curve.Function(from + (to - from) * ((i * 149) % 401) / 400) is var y && double.IsFinite(y)) all.Add(y); // in a mixed order: a slow function gives some from everywhere
        }
        if (all.Count == 0) return (-1, 1);
        all.Sort();
        double low = all[0], high = all[^1], l = all[all.Count / 20], h = all[all.Count - 1 - all.Count / 20];
        if (h > l && high - low > 8 * (h - l)) (low, high) = (l - (h - l) / 2, h + (h - l) / 2);
        if (!(high - low > 1e-12 * Math.Max(Math.Abs(low), Math.Abs(high)))) (low, high) = (low - 1, high + 1);
        double edge = (high - low) * 0.08;
        return double.IsFinite(high - low + edge) ? (low - edge, high + edge) : (-1e300, 1e300);
    }

    // ---------------------------------------------------------------- mouse and keys

    private double X(double px) => _view.X + px / Bounds.Width * _view.Width;
    private double Y(double py) => _view.Y + (1 - py / Bounds.Height) * _view.Height;
    private double Px(double x) => (x - _view.X) / _view.Width * Bounds.Width;
    private double Py(double y) => (1 - (y - _view.Y) / _view.Height) * Bounds.Height;

    private void Move(Rect to)
    {
        // Closer, doubles run out of digits; farther, out of range.
        double size = Math.Max(Math.Abs(to.X), Math.Abs(to.X + to.Width)), height = Math.Max(Math.Abs(to.Y), Math.Abs(to.Y + to.Height));
        if (!(to.Width > 1e-11 * size && to.Width is > 1e-100 and < 1e100 && to.Height > 1e-11 * height && to.Height is > 1e-100 and < 1.5e301)) return;
        _view = to;
        InvalidateVisual();
    }

    private void Zoom(double by, Point at, bool x = true, bool y = true)
    {
        double w = x ? by : 1, h = y ? by : 1;
        Move(new(X(at.X) - at.X / Bounds.Width * _view.Width * w, Y(at.Y) - (1 - at.Y / Bounds.Height) * _view.Height * h, _view.Width * w, _view.Height * h));
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        // Ctrl: only the width, Shift: only the height (some systems turn the wheel sideways with Shift).
        double steps = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
        Zoom(Math.Pow(1.2, -steps), e.GetPosition(this), !e.KeyModifiers.HasFlag(KeyModifiers.Shift), !e.KeyModifiers.HasFlag(KeyModifiers.Control));
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        if (e.ClickCount == 2) Home();
        else { _dragged = e.GetPosition(this); e.Pointer.Capture(this); }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_dragged is { } from)
        {
            Move(new(_view.X - (p.X - from.X) / Bounds.Width * _view.Width, _view.Y + (p.Y - from.Y) / Bounds.Height * _view.Height, _view.Width, _view.Height));
            _dragged = p;
        }
        _pointer = p;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) { _dragged = null; e.Pointer.Capture(null); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) => _dragged = null;
    protected override void OnPointerExited(PointerEventArgs e) { _pointer = null; InvalidateVisual(); }

    private void Home() { _view = _home; InvalidateVisual(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var middle = new Point(Bounds.Width / 2, Bounds.Height / 2);
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left: Move(_view.Translate(new(-_view.Width / 10, 0))); break;
            case Key.Right: Move(_view.Translate(new(_view.Width / 10, 0))); break;
            case Key.Up: Move(_view.Translate(new(0, _view.Height / 10))); break;
            case Key.Down: Move(_view.Translate(new(0, -_view.Height / 10))); break;
            case Key.Add or Key.OemPlus: Zoom(1 / 1.2, middle); break;
            case Key.Subtract or Key.OemMinus: Zoom(1.2, middle); break;
            case Key.Home: Home(); break;
            default: e.Handled = false; break;
        }
    }

    // ---------------------------------------------------------------- the curves

    private void Sample()
    {
        if (_lines.Length == _plot!.Curves.Count && _linesFor == (_view, Bounds.Size)) return;
        _linesFor = (_view, Bounds.Size);
        _lines = [.. _plot.Curves.Select(c => Trace(c.Function))];
    }

    private List<List<Point>> Trace(Func<double, double> f)
    {
        double width = Bounds.Width, height = Bounds.Height;
        // A function that itself adds up an integral can be slow: fewer points then, and the window stays alive.
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 8; i++) f(X(width * (i + 0.5) / 8));
        double each = watch.Elapsed.TotalMilliseconds / 8;
        int count = (int)Math.Clamp(150 / Math.Max(each, 1e-4), 24, width * 2);
        bool quick = count >= width;

        var lines = new List<List<Point>>();
        List<Point>? line = null;
        // Far outside the picture a point only gives the direction of the line; huge numbers would break the drawing.
        Point At(double x, double y) => new(Px(x), Math.Clamp(Py(y), -4 * height, 5 * height));
        double x0 = 0, y0 = double.NaN;
        for (int i = 0; i <= count; i++)
        {
            double x = X(width * i / count), y = f(x);
            if (!double.IsFinite(y)) y = double.NaN;
            if (i > 0 && quick && double.IsNaN(y) != double.IsNaN(y0)) // to the very edge: √x begins at 0
            {
                var (known, lost, value) = double.IsNaN(y) ? (x0, x, y0) : (x, x0, y);
                for (int k = 0; k < 40; k++)
                {
                    double m = (known + lost) / 2, v = f(m);
                    if (double.IsFinite(v)) (known, value) = (m, v); else lost = m;
                }
                if (double.IsNaN(y)) line!.Add(At(known, value)); else lines.Add(line = [At(known, value)]);
            }
            else if (i > 0 && quick && Math.Abs(Py(y) - Py(y0)) > 20 && Jump(f, x0, y0, x, y) is var (a, ya, b, yb))
            {
                line!.Add(At(a, ya));
                lines.Add(line = [At(b, yb)]);
            }
            if (!double.IsNaN(y))
            {
                if (line is null || double.IsNaN(y0) && !quick) lines.Add(line = []);
                line.Add(At(x, y));
            }
            else line = null;
            (x0, y0) = (x, y);
        }
        return lines;
    }

    /// <summary>The two sides of a pole or a step between two points; null where the curve is only steep.</summary>
    private (double, double, double, double)? Jump(Func<double, double> f, double a, double ya, double b, double yb)
    {
        double first = Math.Abs(yb - ya);
        for (int k = 0; k < 40; k++)
        {
            double m = (a + b) / 2, y = f(m);
            if (m <= a || m >= b) break;
            if (!double.IsFinite(y)) return (a, ya, b, yb);
            if (Math.Abs(y - ya) > Math.Abs(yb - y)) (b, yb) = (m, y); else (a, ya) = (m, y);
        }
        return Math.Abs(yb - ya) > first / 4 ? (a, ya, b, yb) : null;
    }

    // ---------------------------------------------------------------- drawing

    private IBrush Brush(string key) => this.TryFindResource(key, ActualThemeVariant, out var b) && b is IBrush brush ? brush : Brushes.Gray;

    private static double Step(double range, double pixels, double apart)
    {
        double raw = range / Math.Max(1, pixels / apart), power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        return (raw / power) switch { <= 1 => power, <= 2 => 2 * power, <= 5 => 5 * power, _ => 10 * power };
    }

    private static string Label(double v, double step) => Math.Abs(v) < step / 2 ? "0" : Number.Inexact(double.Parse(v.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)).ToString();

    /// <summary>A value as exact as the picture is.</summary>
    private static string Short(double v) => double.IsNaN(v) ? "–" : double.IsInfinity(v) ? (v > 0 ? "inf" : "-inf") : Number.Inexact(double.Parse(v.ToString("G6", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)).ToString();

    public override void Render(DrawingContext g)
    {
        var size = Bounds.Size;
        if (size.Width < 2 || size.Height < 2) return;
        g.FillRectangle(Brush("EditorBrush"), new(size));
        if (_plot is null) return;
        Sample();

        IBrush dim = Brush("DimTextBrush"), ink = Brush("SystemControlForegroundBaseHighBrush");
        var grid = new Pen(Brush("BorderSubtleBrush"));
        var axis = new Pen(dim);
        var face = new Typeface(FontFamily.Default);
        FormattedText Text(string s, IBrush b, double points = 11) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, points, b);

        // The grid, and the axes: at 0, or on the edge of the picture when 0 is not in it.
        double sx = Step(_view.Width, size.Width, 90), sy = Step(_view.Height, size.Height, 60);
        double ax = Math.Clamp(Px(0), 0, size.Width - 1), ay = Math.Clamp(Py(0), 0, size.Height - 1);
        static double Crisp(double v) => Math.Floor(v) + 0.5;
        var labels = new List<(FormattedText, Point)>();
        for (double i = Math.Ceiling(_view.X / sx); i * sx <= _view.Right; i++)
        {
            double p = Crisp(Px(i * sx));
            g.DrawLine(grid, new(p, 0), new(p, size.Height));
            var t = Text(Label(i * sx, sx), dim);
            if (i != 0 && p - t.Width / 2 > 2 && p + t.Width / 2 < size.Width - 2) labels.Add((t, new(p - t.Width / 2, ay + 4 + t.Height > size.Height ? ay - t.Height - 3 : ay + 3)));
        }
        for (double i = Math.Ceiling(_view.Y / sy); i * sy <= _view.Bottom; i++)
        {
            double p = Crisp(Py(i * sy));
            g.DrawLine(grid, new(0, p), new(size.Width, p));
            var t = Text(Label(i * sy, sy), dim);
            if (i != 0 && p - t.Height / 2 > 2 && p + t.Height / 2 < size.Height - 2) labels.Add((t, new(ax - t.Width - 6 < 0 ? ax + 5 : ax - t.Width - 5, p - t.Height / 2)));
        }
        g.DrawLine(axis, new(0, Crisp(ay)), new(size.Width, Crisp(ay)));
        g.DrawLine(axis, new(Crisp(ax), 0), new(Crisp(ax), size.Height));

        // The grid is wiped out behind the numbers, the curves are not: the numbers come over them.
        foreach (var (t, at) in labels) g.FillRectangle(Brush("EditorBrush"), new(at.X - 2, at.Y, t.Width + 4, t.Height));

        var colors = (ActualThemeVariant == ThemeVariant.Dark ? Dark : Light).Select(c => (IBrush)new SolidColorBrush(Color.Parse(c))).ToArray();
        for (int c = 0; c < _lines.Length; c++)
        {
            var pen = new Pen(colors[c % colors.Length], 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            foreach (var line in _lines[c]!)
            {
                if (line.Count == 1) { g.DrawEllipse(pen.Brush, null, line[0], 1.5, 1.5); continue; }
                var shape = new StreamGeometry();
                using (var path = shape.Open())
                {
                    path.BeginFigure(line[0], false);
                    foreach (var p in line.Skip(1)) path.LineTo(p);
                    path.EndFigure(false);
                }
                g.DrawGeometry(null, pen, shape);
            }
        }
        foreach (var (t, at) in labels) g.DrawText(t, at);

        double? x = _pointer is { } q && _dragged is null ? X(q.X) : null;
        if (x is null && _plot.Curves.Count < 2) return;
        if (x is not null)
        {
            g.DrawLine(new Pen(dim, 1, DashStyle.Dash), new(Crisp(_pointer!.Value.X), 0), new(Crisp(_pointer.Value.X), size.Height));
        }
        var rows = new List<(IBrush? Color, FormattedText Text)>();
        // Each pixel is this wide; the value is given for a round number in it.
        if (x is { } here) { here = Math.Round(here / (Step(_view.Width, size.Width, 1) / 10)) * (Step(_view.Width, size.Width, 1) / 10); x = here; rows.Add((null, Text($"{_plot.Variable} = {Short(here)}", ink, 13))); }
        for (int c = 0; c < _plot.Curves.Count; c++)
        {
            var curve = _plot.Curves[c];
            string name = curve.Label.Length > 48 ? curve.Label[..47] + "…" : curve.Label;
            double y = x is { } v ? curve.Function(v) : double.NaN;
            rows.Add((colors[c % colors.Length], Text(x is null ? name : $"{name} = {Short(y)}", ink, 13)));
            if (x is null || !double.IsFinite(y)) continue;
            var dot = new Point(Px(x.Value), Py(y));
            if (dot.Y > -10 && dot.Y < size.Height + 10) g.DrawEllipse(colors[c % colors.Length], new Pen(Brush("EditorBrush"), 2), dot, 5, 5);
        }
        double wide = rows.Max(r => r.Text.Width + (r.Color is null ? 0 : 24)) + 18, rowHeight = rows.Max(r => r.Text.Height) + 3;
        // In the corner away from the pointer.
        double left = _pointer is { } at2 && at2.X < wide + 30 && at2.Y < rows.Count * rowHeight + 30 ? size.Width - wide - 10 : 10;
        using (g.PushOpacity(0.92)) g.DrawRectangle(Brush("ChromeBrush"), grid, new Rect(left + 0.5, 10.5, wide, rows.Count * rowHeight + 10), 3, 3);
        for (int i = 0; i < rows.Count; i++)
        {
            double top = 16 + i * rowHeight;
            if (rows[i].Color is { } color) g.FillRectangle(color, new(left + 9, top + rowHeight / 2 - 2.5, 16, 3), 1);
            g.DrawText(rows[i].Text, new(left + 9 + (rows[i].Color is null ? 0 : 24), top));
        }
    }
}
