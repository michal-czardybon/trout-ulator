namespace TroutUlator.Core;

/// <summary>
/// A formula. Never changed after it is made, so parts are shared. Subtraction is adding −1 times, division is multiplying by a
/// power of −1: the rules of algebra have then two cases fewer.
/// </summary>
public abstract class Expr
{
    private string? _key;

    /// <summary>The formula in full precision; equal formulas have equal keys once simplified.</summary>
    internal string Key => _key ??= Printer.Print(this, exact: true);

    public override string ToString() => Printer.Print(this, exact: false);

    internal static Expr N(int n) => new Num(n);
    internal static Expr Q(int n, int d) => new Num(Number.Fraction(n, d));
    internal static Expr F(string name, params Expr[] args) => new Call(name, args);

    public static Expr operator +(Expr a, Expr b) => new Add([a, b]);
    public static Expr operator -(Expr a, Expr b) => new Add([a, -b]);
    public static Expr operator -(Expr a) => a is Num n ? new Num(-n.Value) : new Mul([N(-1), a]);
    public static Expr operator *(Expr a, Expr b) => new Mul([a, b]);
    public static Expr operator /(Expr a, Expr b) => new Mul([a, new Pow(b, N(-1))]);
}

public sealed class Num(Number value) : Expr { public Number Value => value; }

/// <summary>A variable or a constant.</summary>
public sealed class Sym(string name) : Expr
{
    public string Name => name;
    public bool IsConstant => Functions.Constants.ContainsKey(name);
    internal static readonly Sym E = new("e"), Pi = new("pi");
}

public sealed class Add(IReadOnlyList<Expr> terms) : Expr { public IReadOnlyList<Expr> Terms => terms; }
public sealed class Mul(IReadOnlyList<Expr> factors) : Expr { public IReadOnlyList<Expr> Factors => factors; }
public sealed class Pow(Expr @base, Expr exponent) : Expr { public Expr Base => @base; public Expr Exponent => exponent; }
public sealed class Call(string name, IReadOnlyList<Expr> args) : Expr { public string Name => name; public IReadOnlyList<Expr> Args => args; }
public sealed class Equation(Expr left, Expr right) : Expr { public Expr Left => left; public Expr Right => right; }

/// <summary>An integral with limits; its variable is its own.</summary>
public sealed class Integral(Expr body, string variable, Expr from, Expr to) : Expr
{
    public Expr Body => body;
    public string Variable => variable;
    public Expr From => from;
    public Expr To => to;
}

internal static class Tree
{
    public static IEnumerable<Expr> Children(this Expr e) => e switch
    {
        Add a => a.Terms,
        Mul m => m.Factors,
        Pow p => [p.Base, p.Exponent],
        Call c => c.Args,
        Equation q => [q.Left, q.Right],
        Integral i => [i.Body, i.From, i.To],
        _ => [],
    };

    /// <summary>The same formula with other parts.</summary>
    public static Expr Map(this Expr e, Func<Expr, Expr> f) => e switch
    {
        Add a => new Add([.. a.Terms.Select(f)]),
        Mul m => new Mul([.. m.Factors.Select(f)]),
        Pow p => new Pow(f(p.Base), f(p.Exponent)),
        Call c => new Call(c.Name, [.. c.Args.Select(f)]),
        Equation q => new Equation(f(q.Left), f(q.Right)),
        Integral i => new Integral(f(i.Body), i.Variable, f(i.From), f(i.To)),
        _ => e,
    };

    /// <summary>Names without a built-in meaning that the formula depends on.</summary>
    public static HashSet<string> Free(this Expr e)
    {
        Work.Tick();
        if (e is Sym s) return s.IsConstant ? [] : [s.Name];
        var all = new HashSet<string>();
        if (e is Integral i)
        {
            all.UnionWith(i.Body.Free());
            all.Remove(i.Variable);
            all.UnionWith(i.From.Free());
            all.UnionWith(i.To.Free());
            return all;
        }
        foreach (var c in e.Children()) all.UnionWith(c.Free());
        return all;
    }

    public static bool Has(this Expr e, string variable)
    {
        Work.Tick();
        return e switch
        {
            Sym s => s.Name == variable,
            Integral i => i.Variable != variable && i.Body.Has(variable) || i.From.Has(variable) || i.To.Has(variable),
            _ => e.Children().Any(c => c.Has(variable)),
        };
    }

    /// <summary>Whether the value is another one each time.</summary>
    public static bool IsRandom(this Expr e)
    {
        Work.Tick();
        return e is Call { Name: "random" } || e.Children().Any(IsRandom);
    }

    public static Expr Replace(this Expr e, string variable, Expr by) => e.Replace(new Dictionary<string, Expr> { [variable] = by });

    /// <summary>Puts formulas in place of variables, all at once. The variable of an integral inside is renamed when it would catch one of them.</summary>
    public static Expr Replace(this Expr e, IReadOnlyDictionary<string, Expr> by)
    {
        Work.Tick();
        if (e is Sym s) return by.TryGetValue(s.Name, out var r) ? r : e;
        if (e is not Integral i) return e.Map(c => c.Replace(by));
        var inner = by.Where(p => p.Key != i.Variable).ToDictionary();
        var (body, variable) = (i.Body, i.Variable);
        var caught = inner.Where(p => body.Has(p.Key)).SelectMany(p => p.Value.Free()).ToHashSet();
        if (caught.Contains(variable))
        {
            var taken = body.Free();
            int k = 1;
            while (taken.Contains($"{variable}_{k}") || caught.Contains($"{variable}_{k}")) k++;
            body = body.Replace(variable, new Sym($"{variable}_{k}"));
            variable = $"{variable}_{k}";
        }
        return new Integral(body.Replace(inner), variable, i.From.Replace(by), i.To.Replace(by));
    }
}
