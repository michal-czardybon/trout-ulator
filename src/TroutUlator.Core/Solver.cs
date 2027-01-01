using System.Numerics;

namespace TroutUlator.Core;

/// <summary>The solutions of an equation f(x) = 0.</summary>
/// <param name="Values">The solutions in order.</param>
/// <param name="Formulas">Solutions written with other unknowns.</param>
/// <param name="Everywhere">Every number is a solution.</param>
/// <param name="Searched">Where the solutions were looked for; null when these are all there are.</param>
public sealed record Solutions(IReadOnlyList<Number> Values, IReadOnlyList<Expr> Formulas, bool Everywhere, (double From, double To)? Searched);

/// <summary>
/// A polynomial is solved completely: repeated roots are divided out with exact fractions, then the roots lie one by one between those
/// of the derivative. Any other function is searched through a range for changes of sign and for places where it only touches zero.
/// </summary>
internal static class Solver
{
    private const int MaxDegree = 60;

    public static Solutions Solve(Expr f, string v, Context c, (double From, double To)? range)
    {
        f = Algebra.Simplify(f, c.Degrees);
        var unknown = f.Free().Where(n => n != v && c.Values?.ContainsKey(n) != true).ToList();
        if (unknown.Count > 0) return new([], General(f, v, c.Degrees) ?? throw new CalcException(CalcError.UnknownName, unknown[0]), false, null);

        if (!f.Has(v)) return Evaluator.Eval(f, c).IsZero ? new([], [], true, null) : new([], [], false, null);
        if (Coefficients(f, v, c) is { } p)
        {
            var roots = Roots(p, out bool everywhere);
            if (range is var (a, b)) roots = [.. roots.Where(r => r.Value >= a && r.Value <= b)];
            return new(roots, [], everywhere, null);
        }
        return Search(f, v, c, range);
    }

    // ---------------------------------------------------------------- with letters: linear and quadratic

    private static List<Expr>? General(Expr f, string v, bool degrees)
    {
        var p = Algebra.MultiplyOut(f, degrees);
        var k = new List<Expr>();
        for (int i = 0; i < 3; i++)
        {
            if (Bad(p, v)) return null;
            k.Add(Algebra.Simplify(i == 2 ? p.Replace(v, Expr.N(0)) / Expr.N(2) : p.Replace(v, Expr.N(0)), degrees));
            p = Algebra.MultiplyOut(Algebra.Derivative(p, v, degrees), degrees);
        }
        if (p is not Num { Value.IsZero: true }) return null;
        if (k[2].IsNum(0)) return k[1].IsNum(0) ? null : [Algebra.Simplify(-k[0] / k[1], degrees)];
        var root = new Pow(k[1] * k[1] - Expr.N(4) * k[0] * k[2], Expr.Q(1, 2));
        var both = new[] { -k[1] - root, -k[1] + root }.Select(e => Algebra.Simplify(e / (Expr.N(2) * k[2]), degrees)).DistinctBy(e => e.Key);
        return [.. both];
    }

    /// <summary>Whether the variable is anywhere but in a sum of products of whole powers.</summary>
    private static bool Bad(Expr e, string v) => e.Has(v) && e switch
    {
        Sym => false,
        Add or Mul => e.Children().Any(c => Bad(c, v)),
        Pow { Exponent: Num { Value: { IsExact: true, IsInteger: true, Sign: > 0 } } } p => Bad(p.Base, v),
        _ => true,
    };

    // ---------------------------------------------------------------- polynomials; index = power

    private static Number[]? Coefficients(Expr e, string v, Context c)
    {
        Work.Tick();
        if (!e.Has(v)) { var k = Evaluator.Eval(e, c); return [k.IsExact ? k : Number.ExactOf(k.Value)]; }
        switch (e)
        {
            case Sym: return [0, 1];
            case Add a:
            {
                Number[] sum = [0];
                foreach (var t in a.Terms)
                {
                    if (Coefficients(t, v, c) is not { } p) return null;
                    sum = Combine(sum, p, 1);
                }
                return sum;
            }
            case Mul m:
            {
                Number[] product = [1];
                foreach (var t in m.Factors)
                {
                    if (Coefficients(t, v, c) is not { } p || p.Length + product.Length > MaxDegree + 2) return null;
                    product = Multiply(product, p);
                }
                return product;
            }
            case Pow { Exponent: Num { Value: { IsExact: true, IsInteger: true, Sign: > 0 } n } } q when n.Value <= MaxDegree:
            {
                if (Coefficients(q.Base, v, c) is not { } p || (p.Length - 1) * n.Value > MaxDegree) return null;
                Number[] product = [1];
                for (int i = 0; i < (int)n.Value; i++) product = Multiply(product, p);
                return product;
            }
            default: return null;
        }
    }

    private static Number[] Trim(Number[] p)
    {
        int n = p.Length;
        while (n > 1 && p[n - 1].IsZero) n--;
        return p[..n];
    }

    private static Number[] Combine(Number[] a, Number[] b, Number times)
    {
        var r = new Number[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < r.Length; i++) r[i] = (i < a.Length ? a[i] : 0) + (i < b.Length ? b[i] * times : 0);
        return Trim(r);
    }

    private static Number[] Multiply(Number[] a, Number[] b)
    {
        var r = new Number[a.Length + b.Length - 1];
        Array.Fill(r, Number.Zero);
        for (int i = 0; i < a.Length; i++) for (int j = 0; j < b.Length; j++) r[i + j] += a[i] * b[j];
        return Trim(r);
    }

    private static Number[] Slope(Number[] p) => p.Length == 1 ? [0] : [.. p.Skip(1).Select((k, i) => k * (i + 1))];

    private static (Number[] Quotient, Number[] Remainder) Divide(Number[] a, Number[] b)
    {
        var q = new Number[Math.Max(1, a.Length - b.Length + 1)];
        Array.Fill(q, Number.Zero);
        var rest = (Number[])a.Clone();
        for (int i = a.Length - b.Length; i >= 0; i--)
        {
            q[i] = rest[i + b.Length - 1] / b[^1];
            for (int j = 0; j < b.Length; j++) rest[i + j] -= q[i] * b[j];
        }
        return (Trim(q), Trim(rest[..Math.Max(1, Math.Min(a.Length, b.Length - 1))]));
    }

    private static Number At(Number[] p, Number x)
    {
        Number r = 0;
        for (int i = p.Length - 1; i >= 0; i--) r = r * x + p[i];
        return r;
    }

    private static List<Number> Roots(Number[] p, out bool everywhere)
    {
        p = Trim(p);
        everywhere = p.Length == 1 && p[0].IsZero;
        if (p.Length == 1) return [];
        // Without repeated roots: p / gcd(p, p').
        var (a, b) = (p, Slope(p));
        while (b.Length > 1 || !b[0].IsZero)
        {
            if (!b[^1].IsExact) break;
            var lead = b[^1];
            b = [.. b.Select(k => k / lead)]; // keeps the fractions short
            (a, b) = (b, Divide(a, b).Remainder);
        }
        if (a.Length > 1 && a.All(k => k.IsExact)) p = Divide(p, a).Quotient;

        var result = new List<Number>();
        if (p.Length == 2) { result.Add(-p[0] / p[1]); return result; }
        if (p.Length == 3)
        {
            var disc = p[1] * p[1] - p[0] * p[2] * 4;
            if (disc.Sign < 0) return result;
            var root = Number.Pow(disc, Number.Fraction(1, 2));
            // The sum without cancellation, the other root from the product of both.
            var sum = (p[1].Sign < 0 ? -p[1] + root : -p[1] - root) / 2;
            result.Add(sum / p[2]);
            if (!p[1].IsZero) result.Add(p[0] / sum); else if (!sum.IsZero) result.Add(-result[0]);
            return [.. result.OrderBy(r => r.Value)];
        }
        double scale = p.Max(k => Math.Abs(k.Value));
        if (!(scale > 0) || double.IsInfinity(scale)) throw new CalcException(CalcError.TooLarge);
        foreach (double x in Between([.. p.Select(k => k.Value / scale)])) result.Add(Rationalized(p, x));
        return [.. result.DistinctBy(r => r.Value).OrderBy(r => r.Value)];
    }

    /// <summary>The real roots, each found between two neighbouring ones of the derivative.</summary>
    private static List<double> Between(double[] p)
    {
        int n = p.Length - 1;
        if (n == 1) return [-p[0] / p[1]];
        var slope = new double[n];
        for (int i = 0; i < n; i++) slope[i] = p[i + 1] * (i + 1);
        double Value(double x) { double r = 0; for (int i = n; i >= 0; i--) r = r * x + p[i]; return r; }
        double bound = 1 + p.Take(n).Max(k => Math.Abs(k / p[n]));
        double[] stops = [-bound, .. Between(slope).Where(x => Math.Abs(x) < bound), bound];
        var roots = new List<double>();
        for (int i = 1; i < stops.Length; i++)
        {
            double fa = Value(stops[i - 1]), fb = Value(stops[i]);
            if (fa == 0) roots.Add(stops[i - 1]);
            else if (fa < 0 != fb < 0 && fb != 0) roots.Add(Bisect(Value, stops[i - 1], stops[i], fa));
        }
        return roots;
    }

    /// <summary>The fraction next to a root, if that is the root exactly.</summary>
    private static Number Rationalized(Number[] p, double x)
    {
        double rest = x;
        var (n0, d0, n1, d1) = (BigInteger.Zero, BigInteger.One, BigInteger.One, BigInteger.Zero);
        for (int i = 0; i < 20 && Math.Abs(rest) < 1e15; i++)
        {
            var whole = new BigInteger(Math.Floor(rest));
            (n0, d0, n1, d1) = (n1, d1, whole * n1 + n0, whole * d1 + d0);
            if (d1 > 1_000_000) break;
            var candidate = Number.Fraction(n1, d1);
            if (Math.Abs(candidate.Value - x) < 1e-7 * Math.Max(1, Math.Abs(x)) && At(p, candidate).IsZero) return candidate;
            double part = rest - Math.Floor(rest);
            if (part < 1e-12) break;
            rest = 1 / part;
        }
        return Number.Inexact(x);
    }

    private static double Bisect(Func<double, double> f, double a, double b, double fa)
    {
        for (int i = 0; i < 2100; i++)
        {
            double m = a + (b - a) / 2;
            if (m <= a || m >= b) break;
            double fm = f(m);
            if (fm == 0) return m;
            if (fm < 0 == fa < 0) a = m; else b = m;
        }
        return Math.Abs(f(a)) <= Math.Abs(f(b)) ? a : b;
    }

    // ---------------------------------------------------------------- any function

    private static Solutions Search(Expr e, string v, Context c, (double From, double To)? range)
    {
        var f = Evaluator.Compile(e, v, c);
        Func<double, double>? slope = null;
        try { slope = Evaluator.Compile(Algebra.Derivative(e, v, c.Degrees), v, c); }
        catch (CalcException ex) when (ex.Error == CalcError.CannotDifferentiate) { }

        // A wave has solutions without end: a few periods are enough.
        bool wave = Waves(e, v);
        double near = wave ? (c.Degrees ? 360 : 10) : 100;
        var (from, to) = range ?? (-near, near);
        if (!double.IsFinite(from) || !double.IsFinite(to) || from >= to) throw new CalcException(CalcError.Undefined);
        var roots = Scan(f, slope, i => i == Steps ? to : from + (to - from) * i / Steps, out bool everywhere);
        if (roots.Count == 0 && !everywhere && range is null && !wave)
        {
            (from, to) = (-1e6, 1e6); // far away with longer steps, close to 0 with shorter ones
            double t = Math.Asinh(1e9);
            roots = Scan(f, slope, i => 1e-3 * Math.Sinh(t * (2.0 * i / Steps - 1)), out everywhere);
        }
        return new([.. roots.Select(r => Number.Inexact(r))], [], everywhere, (from, to));
    }

    internal static bool Waves(Expr e, string v) => e.Has(v) && (e is Call { Name: "sin" or "cos" or "tan" } || e.Children().Any(c => Waves(c, v)));

    private const int Steps = 20000;

    private static List<double> Scan(Func<double, double> f, Func<double, double>? slope, Func<int, double> place, out bool everywhere)
    {
        var x = new double[Steps + 1];
        var y = new double[Steps + 1];
        int zeros = 0, run = 0;
        for (int i = 0; i <= Steps; i++)
        {
            if (i % 64 == 0) Work.Check();
            x[i] = place(i);
            y[i] = f(x[i]);
            run = y[i] == 0 ? run + 1 : 0;
            zeros = Math.Max(zeros, run);
        }
        everywhere = zeros > 20;
        var roots = new List<double>();
        if (everywhere) return roots;
        void Found(double r)
        {
            r = Snap(f, r);
            if (!roots.Any(q => Math.Abs(q - r) <= 1e-7 * Math.Max(1, Math.Abs(r)))) roots.Add(r);
        }
        for (int i = 0; i <= Steps && roots.Count < 200; i++)
        {
            if (y[i] == 0) { Found(x[i]); continue; }
            if (i == 0) continue;
            double a = y[i - 1], b = y[i];
            bool fa = double.IsFinite(a), fb = double.IsFinite(b);
            if (fa && fb && a != 0 && a < 0 != b < 0)
            {
                double r = Bisect(f, x[i - 1], x[i], a);
                if (Math.Abs(f(r)) <= 1e-6 * Math.Max(Math.Abs(a), Math.Abs(b))) Found(r); // not a pole or a jump
            }
            else if (fa != fb) // the edge of where the function exists: √x
            {
                double lost = fa ? x[i] : x[i - 1], known = fa ? x[i - 1] : x[i], value = fa ? a : b;
                for (int k = 0; k < 200; k++)
                {
                    double m = (lost + known) / 2;
                    if (m == lost || m == known) break;
                    if (double.IsFinite(f(m))) known = m; else lost = m;
                }
                if (Math.Abs(f(known)) <= 1e-6 * Math.Abs(value)) Found(known);
            }
            if (i < 2 || !fa || !fb || !double.IsFinite(y[i - 2]) || a == 0 || b == 0) continue;
            double before = y[i - 2];
            if (before < 0 != a < 0 || a < 0 != b < 0 || Math.Abs(a) > Math.Abs(before) || Math.Abs(a) > Math.Abs(b)) continue;
            // It comes close to zero here and turns back: does it touch?
            double touch = Lowest(f, x[i - 2], x[i]);
            if (slope is not null && slope(x[i - 2]) is var s0 && slope(x[i]) is var s1 && s0 < 0 != s1 < 0)
            {
                double turn = Bisect(slope, x[i - 2], x[i], s0);
                if (Math.Abs(f(turn)) <= Math.Abs(f(touch)) * 2 + 1e-15 * Math.Abs(before)) touch = turn;
            }
            double low = f(touch);
            if (low < 0 != a < 0 && low != 0) // it does cross, twice within a step
            {
                Found(Bisect(f, x[i - 2], touch, before));
                Found(Bisect(f, touch, x[i], low));
            }
            else if (Math.Abs(low) <= 1e-10 * Math.Max(Math.Abs(before), Math.Abs(b))) Found(touch);
        }
        roots.Sort();
        return roots;
    }

    /// <summary>The place nearest to zero (golden section); a place where the sign changes at once.</summary>
    private static double Lowest(Func<double, double> f, double a, double b)
    {
        const double g = 0.6180339887498949;
        bool negative = f(a) < 0;
        double F(double x) => negative ? -f(x) : f(x);
        double c = b - g * (b - a), d = a + g * (b - a), fc = F(c), fd = F(d);
        for (int i = 0; i < 90; i++)
        {
            if (fc < 0) return c;
            if (fd < 0) return d;
            if (fc < fd) { b = d; d = c; fd = fc; c = b - g * (b - a); fc = F(c); }
            else { a = c; c = d; fc = fd; d = a + g * (b - a); fd = F(d); }
        }
        return (a + b) / 2;
    }

    /// <summary>The roundest number that is as good a solution: 2, not 1.9999999999999998.</summary>
    private static double Snap(Func<double, double> f, double x)
    {
        if (x == 0) return 0;
        double own = Math.Abs(f(x));
        for (int digits = 4; digits <= 14; digits++)
        {
            double r = Math.Round(x, digits);
            if (Math.Abs(r - x) < 1e-7 * Math.Max(1, Math.Abs(x)) && Math.Abs(f(r)) <= own) return r;
        }
        return x;
    }
}
