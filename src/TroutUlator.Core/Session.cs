namespace TroutUlator.Core;

/// <summary>A function to be drawn.</summary>
public sealed record Curve(string Label, Func<double, double> Function);

public sealed record Plot(IReadOnlyList<Curve> Curves, string Variable, (double From, double To)? Range)
{
    /// <summary>The range to begin with when none was given: a whole turn or two where degrees go into a wave.</summary>
    public (double From, double To) Usual { get; init; } = (-10, 10);
}

public enum ResultKind { Value, Formula, Solutions, Assigned, Defined, Plot }

/// <summary>The answer to one line.</summary>
public sealed record Result(ResultKind Kind)
{
    public Number Value { get; init; }
    public string Text { get; init; } = "";
    /// <summary>The unknown of an equation, or the name that was given a value or a meaning.</summary>
    public string Name { get; init; } = "";
    public Solutions? Solutions { get; init; }
    public Plot? Plot { get; init; }
    /// <summary>A formula that the line asked for (an antiderivative): a constant may be added to it.</summary>
    public bool PlusConstant { get; init; }
    /// <summary>The same line gives another value the next time.</summary>
    public bool IsRandom { get; init; }
}

/// <summary>The calculator without a window: the values and functions the user has defined, and the last answer.</summary>
public sealed class Session
{
    private sealed record UserFunction(string[] Parameters, Expr Body);

    private readonly Dictionary<string, Number> _values = [];
    private readonly Dictionary<string, UserFunction> _functions = [];

    private bool _drawn; // a random argument of a function was drawn in this line

    public bool Degrees { get; set; }
    public TimeSpan Limit { get; set; } = TimeSpan.FromSeconds(3);

    public Number? Answer { get => _values.TryGetValue("ans", out var a) ? a : null; }

    private Context Now => new(Degrees, _values);

    /// <summary>Calculates a line. With <paramref name="keep"/> off nothing is remembered: for showing the result while the line is typed.</summary>
    public Result Run(string text, bool keep = true) => Work.Within(Limit, () => Line(text, keep));

    private Result Line(string text, bool keep)
    {
        _drawn = false;
        var statement = Parser.Parse(text, _functions.ContainsKey, _values.ContainsKey);
        switch (statement)
        {
            case Assignment a:
            {
                var ready = Ready(a.Body);
                var value = Evaluator.Eval(ready, Now);
                if (keep)
                {
                    _values[a.Name] = _values["ans"] = value;
                    _functions.Remove(a.Name);
                }
                return new(ResultKind.Assigned) { Name = a.Name, Value = value, Text = value.ToString(), IsRandom = _drawn || ready.IsRandom() };
            }
            case Definition d:
            {
                var body = Expand(d.Body, d.Parameters);
                foreach (string name in body.Free()) if (!d.Parameters.Contains(name) && !_values.ContainsKey(name)) throw new CalcException(CalcError.UnknownName, name);
                if (keep)
                {
                    _functions[d.Name] = new(d.Parameters, body);
                    _values.Remove(d.Name);
                }
                return new(ResultKind.Defined) { Name = d.Name, Text = $"{d.Name}({string.Join(", ", d.Parameters)}) = {body}" };
            }
            case Formula { Body: Call { Name: "plot" } plot }: return new(ResultKind.Plot) { Plot = Drawing(plot.Args) };
            case Formula { Body: Call { Name: "solve" } solve }: return Solved(solve.Args, keep);
            case Formula { Body: Equation equation }: return Solved([equation], keep);
            case Formula f: return Calculated(f.Body, keep);
            default: throw new InvalidOperationException();
        }
    }

    /// <summary>Reads functions parted by commas, as in plot(…).</summary>
    public Plot ReadPlot(string text) => Work.Within(Limit, () =>
        Parser.Parse($"plot({text}", _functions.ContainsKey, _values.ContainsKey) is Formula { Body: Call { Name: "plot" } p } ? Drawing(p.Args) : throw new CalcException(CalcError.UnexpectedEnd));

    public void Forget()
    {
        _values.Clear();
        _functions.Clear();
    }

    /// <summary>The user's values and functions as lines that make them again.</summary>
    public IReadOnlyList<string> Save() =>
        [.. _values.Where(p => p.Key != "ans" && double.IsFinite(p.Value.Value)).Select(p => $"{p.Key} {(p.Value.IsExact ? '=' : '≈')} {new Num(p.Value).Key}"),
         .. _functions.Select(p => $"{p.Key}({string.Join(", ", p.Value.Parameters)}) = {p.Value.Body.Key}")];

    public void Load(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            try
            {
                Run(line.Replace('≈', '='));
                // A rounded number must not come back as an exact one: √2² − 2 would be no longer 0.
                if (line.Split('≈') is [var name, _] && _values.TryGetValue(name.Trim(), out var v)) _values[name.Trim()] = Number.Inexact(v.Value);
            }
            catch (CalcException) { } // a line of a later version, or changed by hand
        }
        _values.Remove("ans");
    }

    // ---------------------------------------------------------------- lines

    private Result Calculated(Expr e, bool keep)
    {
        bool antiderivative = e is Call { Name: "integral", Args.Count: 1 or 2 };
        bool formula = antiderivative || e is Call { Name: "diff" } d && !d.Args.Any(a => a is Equation);
        var ready = Ready(e, out bool asked);
        var unknown = ready.Free().Where(x => !_values.ContainsKey(x)).ToList();
        if (formula && ready.Free().Count > 0 || asked && unknown.Count > 0)
        {
            var simple = Algebra.Simplify(Known(ready, e), Degrees);
            return new(ResultKind.Formula) { Text = simple.ToString(), PlusConstant = antiderivative };
        }
        var value = Evaluator.Eval(ready, Now);
        if (keep) _values["ans"] = value;
        return new(ResultKind.Value) { Value = value, Text = value.ToString(), IsRandom = _drawn || ready.IsRandom() };
    }

    /// <summary>Puts the values of the user's variables in, except for the one the command was about.</summary>
    private Expr Known(Expr result, Expr question)
    {
        string? own = question is Call { Name: "diff" or "integral", Args: var args } ? args is [_, Sym s, ..] ? s.Name : Variable([Expand(args[0], [])]) : null;
        return result.Replace(_values.Where(p => p.Key != own).ToDictionary(p => p.Key, p => (Expr)new Num(p.Value)));
    }

    private Result Solved(IReadOnlyList<Expr> args, bool keep)
    {
        var equation = args[0] is Equation q ? q.Left - q.Right : args[0];
        equation = Expand(equation, []);
        string? name = null;
        (double, double)? range = null;
        var rest = args.Skip(1).ToList();
        if (rest is [Sym { IsConstant: false } s, ..]) { name = s.Name; rest.RemoveAt(0); }
        if (rest.Count == 2) range = (Evaluator.Eval(Ready(rest[0]), Now).Value, Evaluator.Eval(Ready(rest[1]), Now).Value);
        else if (rest.Count != 0) throw new CalcException(CalcError.VariableWanted, "solve");
        name ??= Variable([equation]);
        if (range is var (a, b) && a > b) range = (b, a);
        var c = Now;
        if (_values.ContainsKey(name)) c = c with { Values = _values.Where(p => p.Key != name).ToDictionary() };
        var found = Solver.Solve(equation, name, c, range);
        if (keep && found.Values.Count == 1) _values["ans"] = found.Values[0];
        return new(ResultKind.Solutions) { Name = name, Solutions = found };
    }

    private Plot Drawing(IReadOnlyList<Expr> args)
    {
        var all = args.ToList();
        (double, double)? range = null;
        var bodies = all.Select(a => Expand(Body(a), [])).ToList();
        // plot(f, a, b): two numbers at the end are the range.
        if (bodies.Count >= 3 && bodies[^1].Free().Count == 0 && bodies[^2].Free().Count == 0)
        {
            var (a, b) = (Evaluator.Eval(bodies[^2], Now).Value, Evaluator.Eval(bodies[^1], Now).Value);
            if (!double.IsFinite(a) || !double.IsFinite(b) || a == b) throw new CalcException(CalcError.Undefined);
            range = (Math.Min(a, b), Math.Max(a, b));
            bodies.RemoveRange(bodies.Count - 2, 2);
            all.RemoveRange(all.Count - 2, 2);
        }
        if (bodies.Count > 8) throw new CalcException(CalcError.ArgumentCount, "plot", "1–8"); // no more colours that can be told apart
        string name = Variable(bodies);
        foreach (var body in bodies)
            foreach (string other in body.Free())
                if (other != name && !_values.ContainsKey(other)) throw new CalcException(CalcError.UnknownName, other);
        var c = new Context(Degrees, new Dictionary<string, Number>(_values));
        return new([.. bodies.Select((b, i) => new Curve(Body(all[i]).ToString(), Limited(Evaluator.Compile(b, name, c))))], name, range)
        {
            Usual = Degrees && bodies.Any(b => Solver.Waves(b, name)) ? (-360, 360) : (-10, 10),
        };

        static Expr Body(Expr a) => a is Equation { Left: Sym { Name: "y" }, Right: var right } ? right : a is Equation ? throw new CalcException(CalcError.EqualsInside) : a;
    }

    /// <summary>A graph is drawn long after the line was read: each point has a limit of its own.</summary>
    private static Func<double, double> Limited(Func<double, double> f) => x =>
    {
        try { return Work.Within(TimeSpan.FromMilliseconds(50), () => f(x)); }
        catch (CalcException) { return double.NaN; }
    };

    // ---------------------------------------------------------------- what the user defined and what commands stand for

    private Expr Ready(Expr e) => Ready(e, out _);

    private Expr Ready(Expr e, out bool asked)
    {
        bool any = false;
        var r = Expand(e, [], () => any = true);
        asked = any;
        return r;
    }

    /// <summary>Puts in the bodies of functions, and derivatives and integrals in place of the commands.</summary>
    private Expr Expand(Expr e, string[] parameters, Action? asked = null)
    {
        Work.Tick();
        if (e is not Call c) return e.Map(x => Expand(x, parameters, asked));
        if (c.Name is "solve" or "plot") throw new CalcException(CalcError.CommandInside, c.Name);
        if (c.Name == "°") return Degrees ? Expand(c.Args[0], parameters, asked) : Expand(c.Args[0], parameters, asked) * Algebra.Unit(true);
        if (c.Name is not ("diff" or "integral"))
        {
            var args = c.Args.Select(a => a is Equation ? throw new CalcException(CalcError.EqualsInside) : Expand(a, parameters, asked)).ToList();
            if (!_functions.TryGetValue(c.Name, out var f)) return new Call(c.Name, args);
            if (args.Count != f.Parameters.Length) throw new CalcException(CalcError.ArgumentCount, c.Name, f.Parameters.Length);
            // f(random()) draws once, however often f uses its argument. (Not yet while a function is being defined.)
            if (parameters.Length == 0)
                for (int i = 0; i < args.Count; i++)
                    if (args[i].IsRandom() && args[i].Free().All(_values.ContainsKey)) { _drawn = true; args[i] = new Num(Evaluator.Eval(args[i], Now)); }
            return f.Body.Replace(f.Parameters.Zip(args).ToDictionary(p => p.First, p => p.Second));
        }
        if (c.Args[0] is Equation) throw new CalcException(CalcError.EqualsInside);
        var body = Expand(c.Args[0], parameters, asked);
        var rest = c.Args.Skip(1).ToList();
        string Named() // takes the variable off the arguments, if it is written
        {
            if (rest is not [Sym { IsConstant: false } s, ..]) return Variable([body], parameters);
            rest.RemoveAt(0);
            return s.Name;
        }
        if (c.Name == "diff")
        {
            if (rest is [Equation { Left: Sym { IsConstant: false } at, Right: var where }]) // diff(f, x=2)
                return Algebra.Derivative(body, at.Name, Degrees).Replace(at.Name, Expand(where, parameters, asked));
            string v = Named();
            int times = rest.Count == 0 ? 1 : rest is [Num { Value: { IsInteger: true, Value: >= 1 and <= 20 } n }] ? (int)n.Value : throw new CalcException(CalcError.VariableWanted, c.Name);
            asked?.Invoke();
            for (int i = 0; i < times; i++) body = Algebra.Derivative(body, v, Degrees);
            return body;
        }
        else
        {
            // integral(f, a, b) with a letter as the lower limit: three arguments always mean limits.
            string v = rest.Count == 2 ? Variable([body], parameters) : Named();
            if (rest.Count == 2) return new Integral(body, v, Expand(rest[0], parameters, asked), Expand(rest[1], parameters, asked));
            if (rest.Count != 0) throw new CalcException(CalcError.VariableWanted, c.Name);
            asked?.Invoke();
            return Integration.Antiderivative(body, v, Degrees) ?? throw new CalcException(CalcError.CannotIntegrate);
        }
    }

    /// <summary>The unknown that was not named: the only name without a value, else x.</summary>
    private string Variable(IReadOnlyList<Expr> formulas, string[]? parameters = null)
    {
        var free = formulas.SelectMany(f => f.Free()).Distinct().ToList();
        var open = free.Where(n => parameters?.Contains(n) == true || !_values.ContainsKey(n)).ToList();
        if (open.Count == 1) return open[0];
        if (free.Contains("x") || free.Count == 0) return "x";
        if (open.Count == 0 && free.Where(n => n != "ans").ToList() is [var only]) return only;
        throw new CalcException(CalcError.WhichVariable, string.Join(", ", open.Count > 0 ? open : free));
    }
}
