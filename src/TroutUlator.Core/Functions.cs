using System.Numerics;

namespace TroutUlator.Core;

/// <summary>The built-in functions. Those that are only another way to write something (sqrt, exp, cot…) are rewritten as it at once.</summary>
public static class Functions
{
    public static readonly IReadOnlyDictionary<string, double> Constants = new Dictionary<string, double>
    {
        ["pi"] = Math.PI, ["tau"] = Math.Tau, ["e"] = Math.E, ["inf"] = double.PositiveInfinity,
    };

    /// <summary>Commands work on formulas, not on numbers.</summary>
    public static readonly IReadOnlySet<string> Commands = new HashSet<string> { "diff", "integral", "int", "solve", "plot" };

    private static readonly Dictionary<string, (int Min, int Max)> Arity = new()
    {
        ["sin"] = (1, 1), ["cos"] = (1, 1), ["tan"] = (1, 1), ["asin"] = (1, 1), ["acos"] = (1, 1), ["atan"] = (1, 1), ["atan2"] = (2, 2),
        ["sinh"] = (1, 1), ["cosh"] = (1, 1), ["tanh"] = (1, 1), ["asinh"] = (1, 1), ["acosh"] = (1, 1), ["atanh"] = (1, 1),
        ["ln"] = (1, 1), ["log"] = (1, 2), ["abs"] = (1, 1), ["sign"] = (1, 1), ["floor"] = (1, 1), ["ceil"] = (1, 1), ["round"] = (1, 2),
        ["mod"] = (2, 2), ["gcd"] = (2, 99), ["lcm"] = (2, 99), ["min"] = (1, 99), ["max"] = (1, 99), ["fact"] = (1, 1), ["ncr"] = (2, 2), ["npr"] = (2, 2), ["random"] = (0, 2),
        // rewritten by Make
        ["sqrt"] = (1, 1), ["cbrt"] = (1, 1), ["if"] = (2, 3), ["and"] = (1, 99), ["or"] = (1, 99), ["not"] = (1, 1),
        ["rnd"] = (0, 2), ["average"] = (1, 999), ["avg"] = (1, 999), ["root"] = (2, 2), ["power"] = (2, 2), ["exp"] = (1, 1), ["log2"] = (1, 1), ["log10"] = (1, 1),
        ["sec"] = (1, 1), ["csc"] = (1, 1), ["cot"] = (1, 1), ["deg"] = (1, 1), ["rad"] = (1, 1),
        ["diff"] = (1, 3), ["integral"] = (1, 4), ["int"] = (1, 4), ["solve"] = (1, 4), ["plot"] = (1, 12),
    };

    /// <summary>Comparisons are calls with these names and two arguments; true is 1, false is 0.</summary>
    internal static readonly IReadOnlySet<string> Comparisons = new HashSet<string> { "<", "<=", ">", ">=", "=", "<>" };

    /// <summary>Their arguments are conditions: an equals sign in them compares.</summary>
    internal static readonly IReadOnlySet<string> Logic = new HashSet<string> { "if", "and", "or", "not" };

    internal static bool Holds(string comparison, double difference) => comparison switch
    {
        "<" => difference < 0, "<=" => difference <= 0, ">" => difference > 0, ">=" => difference >= 0, "=" => difference == 0, _ => difference != 0,
    };

    public static IEnumerable<string> Names => Arity.Keys;
    public static bool Exists(string name) => Arity.ContainsKey(name);

    internal static Expr Make(string name, IReadOnlyList<Expr> args)
    {
        var (min, max) = Arity[name];
        if (args.Count < min || args.Count > max) throw new CalcException(CalcError.ArgumentCount, name, min == max ? $"{min}" : $"{min}–{max}");
        if (!Commands.Contains(name) && args.Any(a => a is Equation)) throw new CalcException(CalcError.EqualsInside);
        if (name is "random" or "rnd") return args.Count == 1 ? throw new CalcException(CalcError.ArgumentCount, name, "0 / 2") : new Call("random", args);
        var x = args[0];
        return name switch
        {
            "average" or "avg" => new Mul([new Add(args), Expr.Q(1, args.Count)]),
            "sqrt" => new Pow(x, Expr.Q(1, 2)),
            "cbrt" => new Pow(x, Expr.Q(1, 3)),
            "root" => new Pow(x, new Pow(args[1], Expr.N(-1))),
            "power" => new Pow(x, args[1]),
            "int" => new Call("integral", args), // the short name, which the first version had
            "exp" => new Pow(Sym.E, x),
            "log2" => Expr.F("log", x, Expr.N(2)),
            "log10" => Expr.F("log", x),
            "sec" => new Pow(Expr.F("cos", x), Expr.N(-1)),
            "csc" => new Pow(Expr.F("sin", x), Expr.N(-1)),
            "cot" => Expr.F("cos", x) / Expr.F("sin", x),
            "deg" => new Mul([x, Expr.N(180), new Pow(Sym.Pi, Expr.N(-1))]),
            "rad" => new Mul([x, Sym.Pi, Expr.Q(1, 180)]),
            _ => new Call(name, args),
        };
    }

    // ---------------------------------------------------------------- one number, for graphs and searches: NaN where undefined

    internal static Func<double, double>? OfDouble(string name, bool degrees) => name switch
    {
        "sin" => degrees ? SinDegrees : Math.Sin,
        "cos" => degrees ? CosDegrees : Math.Cos,
        "tan" => degrees ? x => SinDegrees(x) / CosDegrees(x) : Math.Tan,
        "asin" => degrees ? x => Math.Asin(x) * (180 / Math.PI) : Math.Asin,
        "acos" => degrees ? x => Math.Acos(x) * (180 / Math.PI) : Math.Acos,
        "atan" => degrees ? x => Math.Atan(x) * (180 / Math.PI) : Math.Atan,
        "sinh" => Math.Sinh, "cosh" => Math.Cosh, "tanh" => Math.Tanh, "asinh" => Math.Asinh, "acosh" => Math.Acosh, "atanh" => Math.Atanh,
        "ln" => Math.Log, "log" => Math.Log10, "abs" => Math.Abs, "sign" => x => double.IsNaN(x) ? x : Math.Sign(x),
        "floor" => Math.Floor, "ceil" => Math.Ceiling, "round" => x => Math.Round(x, MidpointRounding.AwayFromZero), "fact" => x => Gamma(x + 1),
        _ => null,
    };

    private static double SinDegrees(double x)
    {
        double r = Math.IEEERemainder(x, 360);
        return Math.Abs(r) switch { 0 or 180 => 0, 90 => Math.Sign(r), 30 or 150 => Math.Sign(r) * 0.5, _ => Math.Sin(r * (Math.PI / 180)) };
    }

    private static double CosDegrees(double x) => SinDegrees(90 - Math.Abs(Math.IEEERemainder(x, 360)));

    private static readonly double[] Lanczos =
    [
        0.99999999999980993, 676.5203681218851, -1259.1392167224028, 771.32342877765313, -176.61502916214059,
        12.507343278686905, -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7,
    ];

    internal static double Gamma(double x)
    {
        if (x <= 0 && double.IsInteger(x)) return double.NaN;
        if (x < 0.5) return Math.PI / (Math.Sin(Math.PI * x) * Gamma(1 - x));
        if (x > 172) return double.PositiveInfinity;
        if (double.IsInteger(x) && x <= 23) { double f = 1; for (int i = 2; i < x; i++) f *= i; return f; }
        if (double.IsInteger(x - 0.5) && x < 20) { double f = Math.Sqrt(Math.PI); for (double i = 0.5; i < x; i++) f *= i; return f; }
        x -= 1;
        double a = Lanczos[0], t = x + 7.5;
        for (int i = 1; i < 9; i++) a += Lanczos[i] / (x + i);
        double half = Math.Pow(t, (x + 0.5) / 2); // the whole power is too big before e^-t makes it small
        return Math.Sqrt(Math.Tau) * half * Math.Exp(-t) * half * a;
    }

    // ---------------------------------------------------------------- numbers, exact where possible

    internal static Number Apply(string name, IReadOnlyList<Number> a, bool degrees)
    {
        if (name == "random") return Draw(a);
        var x = a[0];
        double v = x.Value;
        switch (name)
        {
            case "<" or "<=" or ">" or ">=" or "=" or "<>":
                // The difference forgives rounding: sqrt(2)^2 = 2 is true.
                return Holds(name, double.IsInfinity(v) || double.IsInfinity(a[1].Value) ? v.CompareTo(a[1].Value) : (x - a[1]).Sign) ? 1 : 0;
            case "not": return x.IsZero ? 1 : 0;
            case "abs": return Number.Abs(x);
            case "sign": return x.Sign;
            case "floor": return Number.Floor(x);
            case "ceil": return -Number.Floor(-x);
            case "round":
            {
                if (a.Count == 2 && (!a[1].IsInteger || Math.Abs(a[1].Value) > 1000)) throw new CalcException(CalcError.Undefined);
                var unit = Number.Pow(10, a.Count == 2 ? a[1] : 0);
                var half = Number.Floor(Number.Abs(x) * unit + Number.Fraction(1, 2)) / unit;
                return x.Sign < 0 ? -half : half;
            }
            case "mod": return x - a[1] * Number.Floor(x / a[1]);
            case "min": return a.Aggregate((p, q) => Number.Compare(p, q) <= 0 ? p : q);
            case "max": return a.Aggregate((p, q) => Number.Compare(p, q) >= 0 ? p : q);
            case "gcd": return Number.Fraction(a.Select(Whole).Aggregate(BigInteger.GreatestCommonDivisor), 1);
            case "lcm":
                return Number.Fraction(a.Select(Whole).Aggregate((p, q) => p.IsZero || q.IsZero ? 0 : BigInteger.Abs(p / BigInteger.GreatestCommonDivisor(p, q) * q)), 1);
            case "fact":
                if (!x.IsInteger) return Result(Gamma(v + 1));
                if (x.Sign < 0) throw new CalcException(CalcError.Undefined);
                return Falling(x, x);
            case "npr": return Falling(x, a[1]);
            case "ncr": return Falling(x, a[1]) / Falling(a[1], a[1]);
            case "atan2": return Result(Math.Atan2(v, a[1].Value) * (degrees ? 180 / Math.PI : 1));
            case "ln": return x.IsOne ? 0 : Logarithm(x, Math.Log);
            case "log":
            {
                Number b = a.Count == 2 ? a[1] : 10;
                if (b.IsOne || b.Sign <= 0) throw new CalcException(CalcError.Undefined);
                var r = a.Count == 1 ? Logarithm(x, Math.Log10) : Logarithm(x, Math.Log) / Logarithm(b, Math.Log);
                Number near = Number.ExactOf(Math.Round(r.Value));
                return x.IsExact && b.IsExact && near.Value is > -4000 and < 4000 && Number.Compare(Number.Pow(b, near), x) == 0 ? near : r;
            }
            case "sin" or "cos" or "tan" when !degrees && !double.IsInfinity(v):
            {
                // sin(π) of the nearest double to π is 1.2E-16; what is meant is 0.
                double noise = Math.Min(4e-16 * Math.Abs(v), 1e-9);
                double s = Math.Sin(v), c = Math.Cos(v);
                if (Math.Abs(v) > 1 && Math.Abs(s) < noise) s = 0;
                if (Math.Abs(c) < noise) c = 0;
                return name switch { "sin" => Neat(s), "cos" => Neat(c), _ => c == 0 ? throw new CalcException(CalcError.Undefined) : s == 0 ? 0 : Result(Math.Tan(v)) };
            }
            default:
            {
                double r = OfDouble(name, degrees)!(v);
                if (name is "tan" && double.IsInfinity(r)) throw new CalcException(CalcError.Undefined);
                return Neat(r);
            }
        }
    }

    /// <summary>From 0 to 1; between whole numbers a whole one, both ends included; between others any.</summary>
    private static Number Draw(IReadOnlyList<Number> a)
    {
        if (a.Count == 0) return Number.Inexact(Random.Shared.NextDouble());
        var (from, to) = Number.Compare(a[0], a[1]) <= 0 ? (a[0], a[1]) : (a[1], a[0]);
        if (!double.IsFinite(from.Value) || !double.IsFinite(to.Value)) throw new CalcException(CalcError.Undefined);
        if (!from.IsInteger || !to.IsInteger) return Number.Inexact(from.Value + (to.Value - from.Value) * Random.Shared.NextDouble());
        if (Math.Abs(from.Value) > 1e18 || Math.Abs(to.Value) > 1e18) throw new CalcException(CalcError.TooLarge);
        return Number.Fraction(Random.Shared.NextInt64((long)Whole(from), (long)Whole(to) + 1), 1);
    }

    private static Number Logarithm(Number x, Func<double, double> log)
    {
        if (x.Sign <= 0) throw new CalcException(CalcError.Undefined);
        // A fraction too big or too small for a double still has a logarithm.
        if (x.IsExact && (x.Value is 0 || double.IsInfinity(x.Value))) return Number.Inexact((BigInteger.Log(x.Numerator) - BigInteger.Log(x.Denominator)) * log(Math.E));
        return Number.Inexact(log(x.Value));
    }

    private static Number Neat(double d) => d is 0 or 1 or -1 or 0.5 or -0.5 ? Number.ExactOf(d) : Result(d);

    private static Number Result(double d) =>
        double.IsNaN(d) ? throw new CalcException(CalcError.Undefined) : double.IsInfinity(d) ? throw new CalcException(CalcError.TooLarge) : Number.Inexact(d);

    private static BigInteger Whole(Number x) => x is { IsInteger: true } && double.IsFinite(x.Value) ? (x.IsExact ? x : Number.ExactOf(x.Value)).Numerator : throw new CalcException(CalcError.Undefined);

    /// <summary>n·(n−1)·… with k factors.</summary>
    private static Number Falling(Number n, Number k)
    {
        var (top, count) = (Whole(n), Whole(k));
        if (top.Sign < 0 || count.Sign < 0) throw new CalcException(CalcError.Undefined);
        if (count > top) return 0;
        if (count > 2000) throw new CalcException(CalcError.TooLarge);
        var r = BigInteger.One;
        for (int i = 0; i < (int)count; i++) r *= top - i;
        return Number.Fraction(r, 1);
    }
}
