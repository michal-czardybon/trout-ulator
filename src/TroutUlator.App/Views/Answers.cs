using TroutUlator.App.Services;
using TroutUlator.Core;

namespace TroutUlator.App.Views;

/// <summary>What the console shows for a result.</summary>
internal static class Answers
{
    private const int MaxShown = 40;

    public static Entry Entry(string line, Result r)
    {
        switch (r.Kind)
        {
            case ResultKind.Value:
                string? fraction = r.Value.FractionText;
                return new(line, [new(r.Text, r.Text)], fraction is null || fraction == line.Replace(" ", "") ? "" : "= " + fraction);
            case ResultKind.Formula: return new(line, [new(r.Text + (r.PlusConstant ? " + C" : ""), r.Text)]);
            case ResultKind.Assigned: return new(line, [new($"{r.Name} = {r.Text}", r.Name) { Value = r.Text }]);
            case ResultKind.Defined: return new(line, [new(r.Text, r.Name + "(")]);
            case ResultKind.Plot: return new(line, [new(Loc.T("Chart.Title"), "")]);
        }
        var s = r.Solutions!;
        string note = s.Searched is var (a, b) ? Loc.T("Calc.Searched", Number.Inexact(a), Number.Inexact(b)) : "";
        if (s.Everywhere) return Words(Loc.T("Calc.Always", r.Name), note);
        List<Piece> pieces = [.. s.Formulas.Select(f => f.ToString()).Concat(s.Values.Select(v => v.ToString())).Select(t => new Piece($"{r.Name} = {t}", t))];
        if (pieces.Count == 0) return Words(Loc.T(s.Searched is null ? "Calc.NoSolutions" : "Calc.NoneFound"), note);
        if (pieces.Count > MaxShown) { pieces.RemoveRange(MaxShown, pieces.Count - MaxShown); pieces.Add(new("…", line)); }
        else if (note.Length == 0 && s.Values.Any(v => v.FractionText is not null)) note = string.Join("   ", s.Values.Select(v => $"{r.Name} = {v.FractionText ?? v.ToString()}"));
        return new(line, pieces, note);

        Entry Words(string text, string more) => new(line, [new(text, line)], more); // a click writes the question again
    }

    public static string Error(CalcException ex) => Loc.T("Error." + ex.Error, ex.Args);
}
