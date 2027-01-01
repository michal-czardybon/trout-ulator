namespace TroutUlator.Core;

/// <summary>Simplifying, multiplying out and differentiating formulas.</summary>
internal static class Algebra
{
    private static readonly HashSet<string> Odd = ["sin", "tan", "asin", "atan", "sinh", "tanh", "asinh", "atanh"], Even = ["cos", "cosh", "abs"];

    public static bool IsNum(this Expr e, int n) => e is Num x && Number.Compare(x.Value, n) == 0;

    // ---------------------------------------------------------------- simplify

    public static Expr Simplify(Expr e, bool degrees)
    {
        Work.Tick();
        switch (e)
        {
            case Num or Sym: return e;
            case Add a: return SumOf(a.Terms.Select(t => Simplify(t, degrees)));
            case Mul m: return ProductOf(m.Factors.Select(f => Simplify(f, degrees)));
            case Pow p: return PowerOf(Simplify(p.Base, degrees), Simplify(p.Exponent, degrees));
            case Call { Name: "if" } c:
            {
                // The branch not taken is left alone: it may have no value.
                var condition = Simplify(c.Args[0], degrees);
                if (condition is Num n) return !n.Value.IsZero ? Simplify(c.Args[1], degrees) : c.Args.Count == 3 ? Simplify(c.Args[2], degrees) : new Call("if", [condition, c.Args[1]]);
                var branches = c.Args.Skip(1).Select(a => Simplify(a, degrees)).ToList();
                return branches.Count == 2 && branches[0].Key == branches[1].Key ? branches[0] : new Call("if", [condition, .. branches]);
            }
            case Call c: return CallOf(c.Name, [.. c.Args.Select(a => Simplify(a, degrees))], degrees);
            case Integral i when Simplify(i.Body, degrees).IsNum(0): return Expr.N(0);
            default: return e.Map(x => Simplify(x, degrees));
        }
    }

    /// <summary>3·x·y as 3 and x·y.</summary>
    private static (Number, Expr?) Split(Expr e) => e switch
    {
        Num n => (n.Value, null),
        Mul { Factors: [Num n, ..] } m => (n.Value, m.Factors.Count == 2 ? m.Factors[1] : new Mul([.. m.Factors.Skip(1)])),
        _ => (1, e),
    };

    private static Expr Times(Number c, Expr? rest) =>
        rest is null ? new Num(c) : c.IsZero ? Expr.N(0) : c.IsOne ? rest : rest is Mul m ? new Mul([new Num(c), .. m.Factors]) : new Mul([new Num(c), rest]);

    private static Expr SumOf(IEnumerable<Expr> terms)
    {
        var parts = new Dictionary<string, (Number C, Expr Body)>();
        Number constant = 0;
        void Put(Number c, Expr? rest)
        {
            if (rest is null) constant += c;
            else if (rest is Add inner) foreach (var t in inner.Terms) { var (ci, ri) = Split(t); Put(c * ci, ri); }
            else parts[rest.Key] = parts.TryGetValue(rest.Key, out var old) ? (old.C + c, rest) : (c, rest);
        }
        foreach (var t in terms) { var (c, rest) = Split(t); Put(c, rest); }

        // c·sin²u + c·cos²u = c
        foreach (var (key, (c, rest)) in parts.ToList())
        {
            if (rest is not Pow { Base: Call { Name: "sin" } sin, Exponent: var two } || !two.IsNum(2)) continue;
            string other = new Pow(new Call("cos", sin.Args), two).Key;
            if (!parts.TryGetValue(other, out var cos) || Number.Compare(cos.C, c) != 0) continue;
            parts.Remove(key);
            parts.Remove(other);
            constant += c;
        }
        var all = parts.Values.Where(p => !p.C.IsZero).OrderByDescending(p => Degree(p.Body)).ThenByDescending(p => p.Body is Mul m ? m.Factors.Count : 1).ThenBy(p => p.Body.Key, StringComparer.Ordinal).Select(p => Times(p.C, p.Body)).ToList();
        if (!constant.IsZero || all.Count == 0) all.Add(new Num(constant));
        return all.Count == 1 ? all[0] : new Add(all);
    }

    private static double Degree(Expr e) => e switch
    {
        Sym { IsConstant: false } => 1,
        Pow { Exponent: Num n } p => Degree(p.Base) * n.Value.Value,
        Mul m => m.Factors.Sum(Degree),
        Add a => a.Terms.Max(Degree),
        _ => 0,
    };

    private static int Rank(Expr e) => e switch
    {
        Num => 0,
        Sym { IsConstant: true } => 1,
        Pow { Base: Sym { IsConstant: true }, Exponent: Num } => 1,
        Pow { Base: Num } => 2,
        Sym or Pow { Base: Sym { IsConstant: false } } => 3,
        Pow { Base: Sym } => 5,
        Call or Pow { Base: Call } => 6,
        _ => 4,
    };

    private static Expr ProductOf(IEnumerable<Expr> factors)
    {
        Number c = 1;
        var powers = new Dictionary<string, (Expr Base, List<Expr> Exponents)>();
        void Put(Expr f)
        {
            if (f is Num n) { c *= n.Value; return; }
            if (f is Mul m) { foreach (var g in m.Factors) Put(g); return; }
            var (b, x) = f is Pow p ? (p.Base, p.Exponent) : (f, Expr.N(1));
            if (!powers.TryGetValue(b.Key, out var entry)) powers[b.Key] = entry = (b, []);
            entry.Exponents.Add(x);
        }
        foreach (var f in factors) Put(f);
        var rest = new List<Expr>();
        foreach (var (b, xs) in powers.Values)
        {
            var p = xs.Count == 1 ? (xs[0].IsNum(1) ? b : new Pow(b, xs[0])) : PowerOf(b, SumOf(xs));
            if (p is Num n) c *= n.Value;
            else if (p is Mul { Factors: [Num k, ..] } m) { c *= k.Value; rest.AddRange(m.Factors.Skip(1)); }
            else if (p is Mul inner) rest.AddRange(inner.Factors);
            else rest.Add(p);
        }
        if (c.IsZero) return Expr.N(0);
        rest = [.. rest.OrderBy(Rank).ThenBy(f => f.Key, StringComparer.Ordinal)];
        return rest.Count == 0 ? new Num(c) : Times(c, rest.Count == 1 ? rest[0] : new Mul(rest));
    }

    private static Expr PowerOf(Expr b, Expr x)
    {
        if (x.IsNum(0)) return Expr.N(1);
        if (x.IsNum(1)) return b;
        if (b.IsNum(1)) return b;
        bool whole = x is Num { Value: { IsExact: true, IsInteger: true } };
        if (x is Num xn)
        {
            if (b is Num bn)
            {
                // √−2 stays as it is: whether it has a value is a question for the calculation.
                if (!whole && (bn.Value.Sign < 0 && (!xn.Value.IsExact || xn.Value.Denominator.IsEven))) return new Pow(b, x);
                var r = Number.Pow(bn.Value, xn.Value);
                if (r.IsExact || !bn.Value.IsExact || !xn.Value.IsExact) return new Num(r);
            }
            if (b is Mul m)
            {
                if (whole) return ProductOf(m.Factors.Select(f => PowerOf(f, x)));
                if (m.Factors[0] is Num { Value: { IsExact: true, Sign: > 0 } k } && Number.Pow(k, xn.Value) is { IsExact: true } root)
                    return ProductOf([new Num(root), PowerOf(Times(1, Split(m).Item2), x)]);
            }
        }
        if (b is Pow p)
        {
            if (whole || p.Base is Sym { Name: "e" } or Num { Value.Sign: > 0 }) return PowerOf(p.Base, ProductOf([p.Exponent, x]));
            if (x.Key == "1/2" && p.Exponent is Num { Value: { IsExact: true, IsInteger: true, Numerator.IsEven: true } }) // √x² = |x|
                return PowerOf(p.Exponent is Num { Value: var n } && (n.Numerator / 2).IsEven ? p.Base : CallOf("abs", [p.Base], false), ProductOf([p.Exponent, x]));
        }
        if (b is Sym { Name: "e" })
        {
            if (x is Call { Name: "ln" } ln) return ln.Args[0];
            if (x is Mul { Factors: [Num k, Call { Name: "ln" } l] }) return PowerOf(l.Args[0], new Num(k.Value));
        }
        return new Pow(b, x);
    }

    private static Expr CallOf(string name, Expr[] args, bool degrees)
    {
        if (name == "random") return new Call(name, args); // a number only when it is calculated, and each time another
        var x = args[0];
        if (args.Length == 1)
        {
            if (name == "ln" && x is Sym { Name: "e" }) return Expr.N(1);
            if (name == "ln" && x is Pow { Base: Sym { Name: "e" } } p) return p.Exponent;
            if (name == "abs" && x is Call { Name: "abs" } or Pow { Base: Sym { Name: "e" } }) { if (name == "abs") return x; }
            var (c, rest) = Split(x);
            if (c.Sign < 0 && rest is not null)
            {
                var positive = Times(-c, rest);
                if (Odd.Contains(name)) return ProductOf([Expr.N(-1), CallOf(name, [positive], degrees)]);
                if (Even.Contains(name)) return CallOf(name, [positive], degrees);
            }
        }
        // sin(0), ln(1), cos(pi): only what comes out exactly.
        if (args.All(a => a.Free().Count == 0 && !a.IsRandom()))
        {
            try
            {
                var r = Evaluator.Eval(new Call(name, args), new Context(degrees));
                if (r.IsExact || args.Any(a => a is Num { Value.IsExact: false })) return new Num(r);
            }
            catch (CalcException ex) when (ex.Error != CalcError.TooComplex) { }
        }
        return new Call(name, args);
    }

    // ---------------------------------------------------------------- multiply out

    public static Expr MultiplyOut(Expr e, bool degrees)
    {
        Work.Tick();
        e = e.Map(c => MultiplyOut(c, degrees));
        if (e is Pow { Base: Add, Exponent: Num { Value: { IsExact: true, IsInteger: true } n } } p && n.Value is >= 2 and <= 12)
            e = new Mul([.. Enumerable.Repeat(p.Base, (int)n.Value)]);
        if (e is not Mul m || !m.Factors.Any(f => f is Add)) return Simplify(e, degrees);
        IReadOnlyList<Expr> sum = [Expr.N(1)];
        foreach (var f in m.Factors)
        {
            var terms = f is Add a ? a.Terms : [f];
            if (sum.Count * terms.Count > 3000) throw new CalcException(CalcError.TooComplex);
            var product = SumOf(sum.SelectMany(s => terms.Select(t => Simplify(new Mul([s, t]), degrees))));
            sum = product is Add q ? q.Terms : [product];
        }
        return SumOf(sum);
    }

    // ---------------------------------------------------------------- derivative

    public static Expr Derivative(Expr e, string v, bool degrees) => Simplify(D(Simplify(e, degrees), v, degrees), degrees);

    private static Expr D(Expr e, string v, bool degrees)
    {
        Work.Tick();
        if (!e.Has(v)) return Expr.N(0);
        switch (e)
        {
            case Sym: return Expr.N(1);
            case Add a: return new Add([.. a.Terms.Select(t => D(t, v, degrees))]);
            case Mul m:
                return new Add([.. m.Factors.Select((f, i) => (Expr)new Mul([D(f, v, degrees), .. m.Factors.Where((_, j) => j != i)]))]);
            case Pow p:
            {
                if (!p.Exponent.Has(v)) return new Mul([p.Exponent, new Pow(p.Base, p.Exponent - Expr.N(1)), D(p.Base, v, degrees)]);
                var ln = Expr.F("ln", p.Base);
                if (!p.Base.Has(v)) return new Mul([e, ln, D(p.Exponent, v, degrees)]);
                return e * (D(p.Exponent, v, degrees) * ln + p.Exponent * D(p.Base, v, degrees) / p.Base);
            }
            case Integral i: // Leibniz
                return new Integral(D(i.Body, v, degrees), i.Variable, i.From, i.To)
                    + i.Body.Replace(i.Variable, i.To) * D(i.To, v, degrees) - i.Body.Replace(i.Variable, i.From) * D(i.From, v, degrees);
            case Call { Name: "if" } c: return new Call("if", [c.Args[0], .. c.Args.Skip(1).Select(a => D(a, v, degrees))]);
            case Call c:
            {
                if (c.Name == "log" && c.Args.Count == 2) return D(Expr.F("ln", c.Args[0]) / Expr.F("ln", c.Args[1]), v, degrees);
                if (c.Args.Count != 1) throw new CalcException(CalcError.CannotDifferentiate, c.Name);
                var u = c.Args[0];
                return Outer(c.Name, u, degrees) * D(u, v, degrees);
            }
            default: throw new CalcException(CalcError.EqualsInside);
        }
    }

    /// <summary>One degree in radians, in the degrees mode: the derivative of sin(x°) is cos(x°)·π/180.</summary>
    public static Expr Unit(bool degrees) => degrees ? Expr.Q(1, 180) * Sym.Pi : Expr.N(1);

    private static Expr Outer(string name, Expr u, bool degrees)
    {
        Expr one = Expr.N(1), two = Expr.N(2), k = Unit(degrees);
        static Expr Root(Expr x) => new Pow(x, Expr.Q(-1, 2));
        Expr square = new Pow(u, two);
        return name switch
        {
            "sin" => k * Expr.F("cos", u),
            "cos" => -(k * Expr.F("sin", u)),
            "tan" => k / new Pow(Expr.F("cos", u), two),
            "asin" => Root(one - square) / k,
            "acos" => -(Root(one - square) / k),
            "atan" => one / (k * (square + one)),
            "sinh" => Expr.F("cosh", u),
            "cosh" => Expr.F("sinh", u),
            "tanh" => one / new Pow(Expr.F("cosh", u), two),
            "asinh" => Root(square + one),
            "acosh" => Root(u - one) * Root(u + one),
            "atanh" => one / (one - square),
            "ln" => one / u,
            "log" => one / (u * Expr.F("ln", Expr.N(10))),
            "abs" => Expr.F("sign", u),
            _ => throw new CalcException(CalcError.CannotDifferentiate, name),
        };
    }
}
