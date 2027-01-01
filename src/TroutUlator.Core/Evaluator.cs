namespace TroutUlator.Core;

/// <summary>What a formula is calculated with.</summary>
internal sealed record Context(bool Degrees, IReadOnlyDictionary<string, Number>? Values = null)
{
    public Context With(string name, Number value)
    {
        var values = Values is null ? [] : new Dictionary<string, Number>(Values);
        values[name] = value;
        return this with { Values = values };
    }
}

internal static class Evaluator
{
    /// <summary>The value, exact as long as possible; an error where there is none.</summary>
    public static Number Eval(Expr e, Context c)
    {
        Work.Tick();
        switch (e)
        {
            case Num n: return n.Value;
            case Sym s:
                if (Functions.Constants.TryGetValue(s.Name, out double k)) return Number.Inexact(k);
                return c.Values is not null && c.Values.TryGetValue(s.Name, out var v) ? v : throw new CalcException(CalcError.UnknownName, s.Name);
            case Add a: { Number r = 0; foreach (var t in a.Terms) r += Eval(t, c); return r; }
            case Mul m:
            {
                Number r = 1;
                foreach (var f in m.Factors)
                    r = f is Pow p && p.Exponent.IsNum(-1) ? r / Eval(p.Base, c) : r * Eval(f, c); // a real division: one rounding, not two
                return r;
            }
            case Pow { Base: Sym { Name: "e" } } p:
            {
                var x = Eval(p.Exponent, c);
                if (x.IsZero) return 1;
                double r = Math.Exp(x.Value);
                return double.IsPositiveInfinity(r) && !double.IsInfinity(x.Value) ? throw new CalcException(CalcError.TooLarge) : Number.Inexact(r);
            }
            case Pow p: return Number.Pow(Eval(p.Base, c), Eval(p.Exponent, c));
            case Call { Name: "if" } f: // only the branch that is chosen: if(x = 0, 1, sin(x)/x)
                return !Eval(f.Args[0], c).IsZero ? Eval(f.Args[1], c) : f.Args.Count == 3 ? Eval(f.Args[2], c) : throw new CalcException(CalcError.Undefined);
            case Call { Name: "and" } f: return f.Args.All(a => !Eval(a, c).IsZero) ? 1 : 0;
            case Call { Name: "or" } f: return f.Args.Any(a => !Eval(a, c).IsZero) ? 1 : 0;
            case Call f: return Functions.Apply(f.Name, [.. f.Args.Select(a => Eval(a, c))], c.Degrees);
            case Integral i: return Number.Inexact(Quadrature.Integrate(Compile(i.Body, i.Variable, c), Eval(i.From, c).Value, Eval(i.To, c).Value));
            default: throw new CalcException(CalcError.EqualsInside);
        }
    }

    /// <summary>A fast function of one variable; NaN or infinity where it has no value.</summary>
    public static Func<double, double> Compile(Expr e, string v, Context c)
    {
        Work.Tick();
        if (!e.Has(v))
        {
            double k;
            try { k = Eval(e, c).Value; }
            catch (CalcException ex) when (ex.Error is CalcError.DivisionByZero or CalcError.Undefined or CalcError.TooLarge) { k = double.NaN; }
            return _ => k;
        }
        switch (e)
        {
            case Sym: return x => x;
            case Add a:
            {
                var t = a.Terms.Select(q => Compile(q, v, c)).ToArray();
                if (t.Length == 2) { var (p, q) = (t[0], t[1]); return x => p(x) + q(x); }
                return x => { double r = 0; foreach (var f in t) r += f(x); return r; };
            }
            case Mul m:
            {
                var t = m.Factors.Select(q => Compile(q, v, c)).ToArray();
                if (t.Length == 2) { var (p, q) = (t[0], t[1]); return x => p(x) * q(x); }
                return x => { double r = 1; foreach (var f in t) r *= f(x); return r; };
            }
            case Pow { Base: Sym { Name: "e" } } p: { var x1 = Compile(p.Exponent, v, c); return x => Math.Exp(x1(x)); }
            case Pow p when !p.Exponent.Has(v):
            {
                var b = Compile(p.Base, v, c);
                Number k;
                try { k = Eval(p.Exponent, c); }
                catch (CalcException ex) when (ex.Error is CalcError.DivisionByZero or CalcError.Undefined or CalcError.TooLarge) { return _ => double.NaN; }
                if (k.IsExact && k.IsInteger)
                {
                    if (k.Value == 2) return x => { double y = b(x); return y * y; };
                    if (k.Value == -1) return x => 1 / b(x);
                }
                return x => Number.Power(b(x), k);
            }
            case Pow p: { var (b, q) = (Compile(p.Base, v, c), Compile(p.Exponent, v, c)); return x => Math.Pow(b(x), q(x)); }
            case Call { Name: "if" or "and" or "or" or "not" } or Call { Args.Count: 2, Name: "<" or "<=" or ">" or ">=" or "=" or "<>" }:
            {
                var f = (Call)e;
                var t = f.Args.Select(a => Compile(a, v, c)).ToArray();
                switch (f.Name)
                {
                    case "if": return x => t[0](x) is var y && double.IsNaN(y) ? y : y != 0 ? t[1](x) : t.Length == 3 ? t[2](x) : double.NaN;
                    case "not": return x => t[0](x) is var y && double.IsNaN(y) ? y : y == 0 ? 1 : 0;
                    case "and": return x => { foreach (var u in t) if (u(x) is var y && (y == 0 || double.IsNaN(y))) return y; return 1; };
                    case "or": return x => { foreach (var u in t) if (u(x) is var y && y != 0) return double.IsNaN(y) ? y : 1; return 0; };
                    default:
                        string name = f.Name;
                        return x =>
                        {
                            double a = t[0](x), b = t[1](x);
                            return double.IsNaN(a) || double.IsNaN(b) ? double.NaN : Functions.Holds(name, a.CompareTo(b)) ? 1 : 0;
                        };
                }
            }
            case Call f when f.Args.Count == 1 && Functions.OfDouble(f.Name, c.Degrees) is { } own: { var u = Compile(f.Args[0], v, c); return x => own(u(x)); }
            case Call f:
            {
                var args = f.Args.Select(a => Compile(a, v, c)).ToArray();
                return x =>
                {
                    try { return Functions.Apply(f.Name, [.. args.Select(a => Number.ExactOf(a(x)))], c.Degrees).Value; }
                    catch (CalcException ex) when (ex.Error != CalcError.TooComplex) { return double.NaN; }
                };
            }
            case Integral i:
                return x =>
                {
                    try { return Eval(i, c.With(v, Number.ExactOf(x))).Value; }
                    catch (CalcException ex) when (ex.Error != CalcError.TooComplex) { return double.NaN; }
                };
            default: throw new CalcException(CalcError.EqualsInside);
        }
    }
}
