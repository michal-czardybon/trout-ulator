namespace TroutUlator.Core;

/// <summary>
/// Antiderivatives by the methods of a school book: a table, substitution, parts, partial fractions of a quadratic. Each result is
/// differentiated and compared with the question at several points, so a wrong formula is never shown, only "not found".
/// </summary>
internal sealed class Integration
{
    private readonly string _v;
    private readonly bool _degrees;
    private readonly Expr _x, _k;
    private int _steps;

    private Integration(string v, bool degrees) => (_v, _degrees, _x, _k) = (v, degrees, new Sym(v), Algebra.Unit(degrees));

    public static Expr? Antiderivative(Expr f, string v, bool degrees)
    {
        f = Algebra.Simplify(f, degrees);
        var found = new Integration(v, degrees).Find(f, 0);
        if (found is null) return null;
        found = Simplest(found, v, degrees);
        return Agrees(found, f, v, degrees) ? found : null;
    }

    /// <summary>Without the constant that substitution may leave, multiplied out if that is shorter.</summary>
    private static Expr Simplest(Expr e, string v, bool degrees)
    {
        static Expr Plain(Expr e, string v) => e is Add a && a.Terms.Where(t => t.Has(v)).ToList() is { Count: > 0 } own && own.Count < a.Terms.Count ? (own.Count == 1 ? own[0] : new Add(own)) : e;
        var short1 = Plain(Algebra.Simplify(e, degrees), v);
        try
        {
            var short2 = Plain(Algebra.MultiplyOut(e, degrees), v);
            return short2.ToString().Length < short1.ToString().Length ? short2 : short1;
        }
        catch (CalcException ex) when (ex.Error != CalcError.TooComplex) { return short1; }
    }

    private static bool Agrees(Expr found, Expr f, string v, bool degrees)
    {
        var d = Algebra.Derivative(found, v, degrees);
        var others = f.Free().Where(n => n != v).Order().ToList();
        int good = 0;
        for (int round = 0; round < 3; round++)
        {
            var c = new Context(degrees, others.Select((n, i) => (n, value: Number.Inexact(0.7 + 0.61 * i + 0.37 * round))).ToDictionary(p => p.n, p => p.value));
            var (p, q) = (Evaluator.Compile(d, v, c), Evaluator.Compile(f, v, c));
            foreach (double x in new[] { -7.3, -2.1, -0.83, -0.31, 0.17, 0.57, 0.91, 1.7, 3.9, 11.3 })
            {
                double a = p(x), b = q(x);
                if (!double.IsFinite(a) || !double.IsFinite(b)) continue;
                if (Math.Abs(a - b) > 1e-6 * (1 + Math.Abs(a) + Math.Abs(b))) return false;
                good++;
            }
            if (others.Count == 0) break;
        }
        return good >= 2;
    }

    private Expr S(Expr e) => Algebra.Simplify(e, _degrees);
    private Expr D(Expr e) => Algebra.Derivative(e, _v, _degrees);
    private static Expr N(int n) => Expr.N(n);
    private static Expr F(string name, Expr x) => Expr.F(name, x);
    private static Expr Root(Expr x) => new Pow(x, Expr.Q(1, 2));
    private static Expr Sq(Expr x) => new Pow(x, N(2));
    private static Expr LnAbs(Expr x) => F("ln", F("abs", x));

    /// <summary>a and b of a·x + b.</summary>
    private (Expr A, Expr B)? Linear(Expr e)
    {
        if (!e.Has(_v)) return null;
        Expr a;
        try { a = D(e); } catch (CalcException ex) when (ex.Error == CalcError.CannotDifferentiate) { return null; }
        if (a.Has(_v)) return null;
        var b = Algebra.MultiplyOut(e - a * _x, _degrees);
        return b.Has(_v) || a.IsNum(0) ? null : (a, b);
    }

    private (Expr A, Expr B, Expr C)? Quadratic(Expr e)
    {
        e = Algebra.MultiplyOut(e, _degrees);
        if (!Polynomial(e) || Algebra.MultiplyOut(D(D(e)) / N(2), _degrees) is var a && (a.Has(_v) || a.IsNum(0))) return null;
        return Linear(Algebra.MultiplyOut(e - a * Sq(_x), _degrees)) is var (b, c) ? (a, b, c)
            : Algebra.MultiplyOut(e - a * Sq(_x), _degrees) is var rest && !rest.Has(_v) ? (a, N(0), rest) : null;
    }

    private bool Polynomial(Expr e) => !e.Has(_v) || e switch
    {
        Sym => true,
        Add or Mul => e.Children().All(Polynomial),
        Pow { Exponent: Num { Value: { IsExact: true, IsInteger: true, Sign: > 0 } } } p => Polynomial(p.Base),
        _ => false,
    };

    private Expr? Find(Expr f, int depth)
    {
        Work.Tick();
        if (depth > 6 || ++_steps > 400) return null;
        if (!f.Has(_v)) return f * _x;
        if (f is Add sum)
        {
            var parts = sum.Terms.Select(t => Find(t, depth)).ToList();
            if (parts.All(p => p is not null)) return new Add(parts!);
        }
        if (f is Mul m && m.Factors.Where(x => !x.Has(_v)).ToList() is { Count: > 0 } constants)
            return Find(S(new Mul([.. m.Factors.Where(x => x.Has(_v))])), depth) is { } rest ? new Mul([.. constants, rest]) : null;

        if ((Table(f) ?? Rational(f) ?? Parts(f, depth) ?? Cyclic(f) ?? Substitute(f, depth)) is { } found) return found;

        var open = Algebra.MultiplyOut(f, _degrees);
        if (open.Key != f.Key && open is Add) return Find(open, depth + 1);
        var half = S(HalfAngles(f));
        return half.Key != f.Key ? Find(Algebra.MultiplyOut(half, _degrees), depth + 1) : null;
    }

    private Expr? Table(Expr f)
    {
        switch (f)
        {
            case Sym: return Sq(_x) / N(2);
            case Pow p when !p.Exponent.Has(_v) && Linear(p.Base) is var (a, _):
                return p.Exponent.IsNum(-1) ? LnAbs(p.Base) / a : new Pow(p.Base, p.Exponent + N(1)) / (a * (p.Exponent + N(1)));
            case Pow p when !p.Base.Has(_v) && Linear(p.Exponent) is var (a, _): return f / (a * F("ln", p.Base));
            case Pow { Base: Call { Name: "cos" or "cosh" } c } p when p.Exponent.IsNum(-2) && Linear(c.Args[0]) is var (a, _):
                return c.Name == "cos" ? F("tan", c.Args[0]) / (a * _k) : F("tanh", c.Args[0]) / a;
            case Pow { Base: Call { Name: "sin" } c } p when p.Exponent.IsNum(-2) && Linear(c.Args[0]) is var (a, _):
                return -(F("cos", c.Args[0]) / (F("sin", c.Args[0]) * a * _k));
            case Pow { Base: Call { Name: "sin" or "cos" } c } p when p.Exponent.IsNum(-1) && Linear(c.Args[0]) is var (a, _):
                var (s, co) = (F("sin", c.Args[0]), F("cos", c.Args[0]));
                return (c.Name == "cos" ? LnAbs((N(1) + s) / co) : LnAbs((N(1) - co) / s)) / (a * _k);
            case Pow p when p.Exponent is Num e && e.Key is "1/2" or "-1/2" && Quadratic(p.Base) is var (a, b, c):
                return RootOfQuadratic(p, a, b, c, inverse: p.Exponent.Key == "-1/2");
            case Call { Args: [var u] } call when Linear(u) is var (a, _):
            {
                Expr? r = call.Name switch
                {
                    "sin" => -(F("cos", u) / _k),
                    "cos" => F("sin", u) / _k,
                    "tan" => -(LnAbs(F("cos", u)) / _k),
                    "sinh" => F("cosh", u),
                    "cosh" => F("sinh", u),
                    "tanh" => F("ln", F("cosh", u)),
                    "ln" => u * f - u,
                    "log" => u * f - u / F("ln", N(10)),
                    "abs" => u * f / N(2),
                    "sign" => F("abs", u),
                    "asin" => u * f + Root(N(1) - Sq(u)) / _k,
                    "acos" => u * f - Root(N(1) - Sq(u)) / _k,
                    "atan" => u * f - F("ln", Sq(u) + N(1)) / (N(2) * _k),
                    "asinh" => u * f - Root(Sq(u) + N(1)),
                    "acosh" => u * f - Root(u - N(1)) * Root(u + N(1)),
                    "atanh" => u * f + F("ln", N(1) - Sq(u)) / N(2),
                    _ => null,
                };
                return r is null ? null : r / a;
            }
        }
        return null;
    }

    private bool? SignOf(Expr e)
    {
        if (e.Free().Count > 0) return null;
        try { return Evaluator.Eval(e, new(_degrees)).Sign > 0; } catch (CalcException) { return null; }
    }

    private Expr? RootOfQuadratic(Pow f, Expr a, Expr b, Expr c, bool inverse)
    {
        if (SignOf(a) is not { } up) return null;
        // q = a·x² + b·x + c; disc = 4ac − b²
        Expr q = f.Base, slope = N(2) * a * _x + b, disc = S(N(4) * a * c - b * b);
        Expr plain; // ∫ 1/√q
        if (up) plain = LnAbs(N(2) * Root(a) * Root(q) + slope) / Root(a);
        else
        {
            if (SignOf(-disc) is not true) return null;
            plain = -(_k * F("asin", slope / Root(-disc)) / Root(-a));
        }
        return inverse ? plain : slope * Root(q) / (N(4) * a) + disc * plain / (N(8) * a);
    }

    /// <summary>Polynomial over a linear or a quadratic one, after the division.</summary>
    private Expr? Rational(Expr f)
    {
        var factors = f is Mul m ? m.Factors : [f];
        var under = factors.Where(x => x is Pow { Exponent: Num { Value: { IsExact: true, IsInteger: true, Sign: < 0 } } }).ToList();
        if (under.Count == 0 || !factors.Except(under).All(Polynomial)) return null;
        Expr den = Algebra.MultiplyOut(new Mul([.. under.Select(u => new Pow(((Pow)u).Base, new Num(-((Num)((Pow)u).Exponent).Value)))]), _degrees);
        Expr num = Algebra.MultiplyOut(new Mul([N(1), .. factors.Except(under)]), _degrees);
        if (!Polynomial(den)) return null;
        var (top, bottom) = (Coefficients(num), Coefficients(den));
        if (top is null || bottom is null || bottom.Count is < 2 or > 3) return null;

        Expr result = N(0);
        while (top.Count >= bottom.Count) // the division
        {
            int shift = top.Count - bottom.Count;
            var ratio = S(top[^1] / bottom[^1]);
            result += ratio * new Pow(_x, N(shift + 1)) / N(shift + 1);
            for (int i = 0; i < bottom.Count; i++) top[i + shift] = Algebra.MultiplyOut(top[i + shift] - ratio * bottom[i], _degrees);
            top.RemoveAt(top.Count - 1);
        }
        if (top.Count == 0 || top.All(t => t.IsNum(0))) return result;
        if (bottom.Count == 2) return result + top[0] * LnAbs(den) / bottom[1];

        // (p·x + q)/(a·x² + b·x + c)
        var (a, b, c) = (bottom[2], bottom[1], bottom[0]);
        var (p, q) = (top.Count > 1 ? top[1] : N(0), top[0]);
        Expr disc = S(N(4) * a * c - b * b), slope = N(2) * a * _x + b;
        result += p * LnAbs(den) / (N(2) * a);
        var left = S(q - p * b / (N(2) * a));
        if (left.IsNum(0)) return result;
        if (disc.IsNum(0)) return result - left * N(2) / slope;
        if (SignOf(disc) is not { } positive) return null;
        var root = S(Root(positive ? disc : -disc));
        return result + left * (positive ? N(2) * _k * F("atan", slope / root) / root : LnAbs((slope - root) / (slope + root)) / root);
    }

    private List<Expr>? Coefficients(Expr p)
    {
        var all = new List<Expr>();
        for (int i = 0; i <= 12; i++)
        {
            all.Add(Algebra.MultiplyOut(p.Replace(_v, N(0)) / new Num(Functions.Apply("fact", [i], false)), _degrees));
            if (!p.Has(_v)) return all;
            p = Algebra.MultiplyOut(D(p), _degrees);
        }
        return null;
    }

    /// <summary>Polynomial times e^x, sin, cos…: the polynomial is differentiated away; times a logarithm or an inverse function: that is.</summary>
    private Expr? Parts(Expr f, int depth)
    {
        var factors = f is Mul m ? m.Factors : [f];
        var poly = factors.Where(Polynomial).ToList();
        var others = factors.Where(x => !Polynomial(x)).ToList();
        if (others.Count != 1) return null;
        Expr u = S(new Mul([N(1), .. poly])), g = others[0]; // ln²x is 1·ln²x
        bool easy = g is Call { Name: "sin" or "cos" or "sinh" or "cosh" } s && Linear(s.Args[0]) is not null
            || g is Pow p && !p.Base.Has(_v) && Linear(p.Exponent) is not null;
        if (!easy)
        {
            if (g is not (Call { Name: "ln" or "log" or "asin" or "acos" or "atan" or "asinh" or "atanh" } or Pow { Base: Call { Name: "ln" }, Exponent: Num { Value: { IsExact: true, IsInteger: true, Sign: > 0 } } })) return null;
            if (Find(u, depth + 1) is not { } big) return null;
            big = Algebra.MultiplyOut(big, _degrees);
            return Find(S(big * D(g)), depth + 1) is { } back ? big * g - back : null;
        }
        Expr sum = N(0);
        for (int sign = 1; !u.IsNum(0); sign = -sign, u = Algebra.MultiplyOut(D(u), _degrees))
        {
            if (Table(g) is not { } next) return null;
            g = S(next);
            sum += N(sign) * u * g;
            if (g is Mul { Factors: var all } && all.Where(x => x.Has(_v)).ToList() is [var core]) // the constant would hide the function from the table
            {
                u = S(new Mul([u, .. all.Where(x => !x.Has(_v))]));
                g = core;
            }
        }
        return sum;
    }

    /// <summary>e^(ax+b)·sin(cx+d), where parts come back to the beginning.</summary>
    private Expr? Cyclic(Expr f)
    {
        if (f is not Mul { Factors: [Pow { Base: Sym { Name: "e" } } p, Call { Name: "sin" or "cos", Args: [var u] } t] } || Linear(p.Exponent) is not var (a, _) || Linear(u) is not var (c, _)) return null;
        c = S(c * _k);
        var (s, co) = (F("sin", u), F("cos", u));
        return p * (t.Name == "sin" ? a * s - c * co : a * co + c * s) / (Sq(a) + Sq(c));
    }

    /// <summary>g(u(x))·u'(x): tries every part of the formula as u.</summary>
    private Expr? Substitute(Expr f, int depth)
    {
        var tried = new HashSet<string>();
        foreach (var u in Inside(f).Where(u => u is not (Sym or Num) && u.Has(_v)).OrderByDescending(u => u.Key.Length).ToList())
        {
            if (!tried.Add(u.Key) || u.Key == f.Key || tried.Count > 12) continue;
            Expr slope;
            try { slope = D(u); } catch (CalcException ex) when (ex.Error == CalcError.CannotDifferentiate) { continue; }
            if (slope.IsNum(0)) continue;
            string t = _v + "_u";
            var g = Linear(u) is var (a, b) ? f.Replace(_v, (new Sym(t) - b) / a) / a : Swap(S(f / slope), u, new Sym(t));
            if (g.Has(_v)) g = Swap(Algebra.MultiplyOut(f / slope, _degrees), u, new Sym(t));
            if (g.Has(_v)) continue;
            var inner = new Integration(t, _degrees) { _steps = _steps };
            var found = inner.Find(S(g), depth + 2);
            _steps = inner._steps;
            if (found is not null) return found.Replace(t, u);
        }
        return null;
    }

    private static IEnumerable<Expr> Inside(Expr e) => e.Children().SelectMany(c => Inside(c).Prepend(c));

    private static Expr Swap(Expr e, Expr part, Expr by)
    {
        Work.Tick();
        if (e.Key == part.Key) return by;
        // u² under x⁴, e^x under e^(2x)
        if (e is Pow { Exponent: Num n } p && part is Pow { Exponent: Num k } q && p.Base.Key == q.Base.Key && (n.Value / k.Value) is { IsExact: true, IsInteger: true } times)
            return new Pow(by, new Num(times));
        return e.Map(c => Swap(c, part, by));
    }

    /// <summary>sin²u = (1 − cos 2u)/2 and its like; sin³u = (1 − cos²u)·sin u.</summary>
    private static Expr HalfAngles(Expr e)
    {
        if (e is Pow { Base: Call { Name: "sin" or "cos", Args: [var u] } c, Exponent: Num { Value: { IsExact: true, IsInteger: true } n } } && n.Value is >= 2 and <= 12)
        {
            int k = (int)n.Value;
            if (k % 2 == 1) return c * new Pow(N(1) - Sq(F(c.Name == "sin" ? "cos" : "sin", u)), N(k / 2));
            var cos = F("cos", N(2) * u);
            return new Pow((c.Name == "sin" ? N(1) - cos : N(1) + cos) / N(2), N(k / 2));
        }
        return e.Map(HalfAngles);
    }
}
