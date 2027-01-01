using System.Globalization;
using System.Numerics;

namespace TroutUlator.Core;

/// <summary>Writes a formula so that the calculator can read it again.</summary>
internal static class Printer
{
    private const int Sum = 1, Product = 2, Power = 3, Atom = 4;

    public static string Print(Expr e, bool exact) => Part(e, exact);

    private static string Part(Expr e, bool exact) => e is Call { Name: "=" } ? $"({Text(e, exact).Text})" : Text(e, exact).Text;

    private static string At(Expr e, int level, bool exact)
    {
        var (text, own) = Text(e, exact);
        return own < level ? $"({text})" : text;
    }

    private static (string Text, int Level) Text(Expr e, bool exact)
    {
        Work.Tick();
        switch (e)
        {
            case Num n: return OfNumber(n.Value, exact);
            case Sym s: return (s.Name, Atom);
            case Call { Name: "°" } d: return ($"{At(d.Args[0], Atom, exact)}°", Atom);
            case Call c when Functions.Comparisons.Contains(c.Name): return ($"{At(c.Args[0], Sum, exact)} {c.Name} {At(c.Args[1], Sum, exact)}", 0);
            case Call c:
                // Where an equals sign would make an equation, a comparison goes into brackets.
                bool logic = Functions.Logic.Contains(c.Name);
                return ($"{c.Name}({string.Join(", ", c.Args.Select(a => logic ? Text(a, exact).Text : Part(a, exact)))})", Atom);
            case Equation q: return ($"{Text(q.Left, exact).Text} = {Text(q.Right, exact).Text}", 0);
            case Integral i: return ($"integral({Text(i.Body, exact).Text}, {i.Variable}, {Text(i.From, exact).Text}, {Text(i.To, exact).Text})", Atom);
            case Add a:
            {
                string text = "";
                foreach (var term in a.Terms)
                {
                    string t = At(term, Product, exact);
                    text += text.Length == 0 ? t : t[0] == '-' ? " - " + t[1..] : " + " + t;
                }
                return (text, Sum);
            }
            case Pow p when p.Exponent is Num { Value: { IsExact: true } x }:
                if (x.Sign < 0) return OfProduct([e], exact);
                if (x.Numerator.IsOne && x.Denominator == 2) return ($"sqrt({Text(p.Base, exact).Text})", Atom);
                if (x.Numerator.IsOne && x.Denominator == 3) return ($"cbrt({Text(p.Base, exact).Text})", Atom);
                return ($"{At(p.Base, Atom, exact)}^{At(p.Exponent, Atom, exact)}", Power);
            case Pow p: return ($"{At(p.Base, Atom, exact)}^{At(p.Exponent, Atom, exact)}", Power);
            case Mul m: return OfProduct(m.Factors, exact);
            default: throw new InvalidOperationException(e.GetType().Name);
        }
    }

    private static (string, int) OfNumber(Number v, bool exact)
    {
        string text;
        if (v.IsExact && !v.IsInteger && (exact || v.Denominator <= 10000)) text = $"{v.Numerator}/{v.Denominator}";
        else if (!exact) text = v.ToString();
        else text = v.IsExact ? v.Numerator.ToString(CultureInfo.InvariantCulture)
            : double.IsInfinity(v.Value) ? v.ToString() : v.Value.ToString("R", CultureInfo.InvariantCulture);
        return (text, text[0] == '-' || text.Contains('/') ? Product : Atom);
    }

    /// <summary>Negative powers go under the line: 3*x^2/(2*y).</summary>
    private static (string, int) OfProduct(IReadOnlyList<Expr> factors, bool exact)
    {
        bool negative = false;
        List<string> over = [], under = [];
        foreach (var f in factors)
        {
            if (f is Num n)
            {
                var v = n.Value;
                if (v.Sign < 0) { negative = !negative; v = -v; }
                if (v.IsExact && (exact || v.Denominator <= 10000))
                {
                    if (!v.Numerator.IsOne) over.Add(OfNumber(Number.Fraction(v.Numerator, 1), exact).Item1);
                    if (!v.Denominator.IsOne) under.Add(OfNumber(Number.Fraction(v.Denominator, 1), exact).Item1);
                }
                else over.Add(OfNumber(v, exact).Item1);
            }
            else if (f is Pow { Exponent: Num { Value: { IsExact: true, Sign: < 0 } x } } p)
                under.Add(At(x.Numerator == BigInteger.MinusOne && x.Denominator.IsOne ? p.Base : new Pow(p.Base, new Num(-x)), Power, exact));
            else over.Add(At(f, Power, exact));
        }
        string text = over.Count == 0 ? "1" : string.Join("*", over);
        if (under.Count == 1) text += "/" + under[0];
        else if (under.Count > 1) text += "/(" + string.Join("*", under) + ")";
        bool single = over.Count <= 1 && under.Count == 0 && !negative;
        return ((negative ? "-" : "") + text, single ? Power : Product);
    }
}
