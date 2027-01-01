using System.Text;

namespace TroutUlator.Core;

/// <summary>What one line says.</summary>
internal abstract record Statement;
internal sealed record Formula(Expr Body) : Statement;
internal sealed record Assignment(string Name, Expr Body) : Statement;
internal sealed record Definition(string Name, string[] Parameters, Expr Body) : Statement;

/// <summary>
/// Reads a line. Multiplication may be left out (2pi, 3(x+1)); it binds like a written one, so 1/2x is x/2. Brackets open at the end close
/// themselves. A decimal comma is understood outside the brackets of a function, where a comma parts the arguments.
/// </summary>
internal sealed class Parser
{
    private enum Kind { Number, Name, Sign, End }
    private readonly record struct Token(Kind Kind, string Text, int At, bool SpaceBefore = false);

    private readonly List<Token> _tokens = [];
    private readonly Func<string, bool> _isFunction, _isVariable;
    private int _i;

    private Parser(string text, Func<string, bool> isFunction, Func<string, bool> isVariable)
    {
        (_isFunction, _isVariable) = (isFunction, isVariable);
        Split(text);
    }

    /// <param name="text">The line.</param>
    /// <param name="isFunction">Whether the user has defined a function of this name.</param>
    /// <param name="isVariable">Whether the user has given this name a value.</param>
    public static Statement Parse(string text, Func<string, bool> isFunction, Func<string, bool> isVariable) => new Parser(text, isFunction, isVariable).Line();

    // ---------------------------------------------------------------- tokens

    private void Split(string s)
    {
        var calls = new Stack<bool>(); // for each open bracket: whether it is that of a function
        int i = 0;
        bool space = false;
        while (i < s.Length)
        {
            char c = s[i];
            int at = i;
            if (char.IsWhiteSpace(c)) { i++; space = true; continue; }
            if (char.IsAsciiDigit(c) || c == '.' && i + 1 < s.Length && char.IsAsciiDigit(s[i + 1]))
            {
                while (i < s.Length && char.IsAsciiDigit(s[i])) i++;
                bool comma = i + 1 < s.Length && s[i] == ',' && char.IsAsciiDigit(s[i + 1]) && !calls.Contains(true);
                if (i < s.Length && (s[i] == '.' || comma)) { i++; while (i < s.Length && char.IsAsciiDigit(s[i])) i++; }
                if (i < s.Length && s[i] is 'e' or 'E')
                {
                    int j = i + 1;
                    if (j < s.Length && s[j] is '+' or '-' or '−') j++;
                    if (j < s.Length && char.IsAsciiDigit(s[j])) { while (j < s.Length && char.IsAsciiDigit(s[j])) j++; i = j; }
                }
                _tokens.Add(new(Kind.Number, s[at..i].Replace(',', '.').Replace('−', '-'), at, space));
            }
            else if (c is 'π' or 'τ' or '∞') { i++; _tokens.Add(new(Kind.Name, c switch { 'π' => "pi", 'τ' => "tau", _ => "inf" }, at, space)); }
            else if (char.IsLetter(c) || c == '_')
            {
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_') && s[i] is not ('π' or 'τ')) i++;
                _tokens.Add(new(Kind.Name, s[at..i], at, space));
            }
            else if (c is '⁻' && i + 1 < s.Length && s[i + 1] == '¹') { i += 2; _tokens.Add(new(Kind.Sign, "⁻¹", at, space)); }
            else
            {
                i++;
                string sign = c switch { '×' or '·' or '⋅' or '∙' => "*", '÷' or '∕' or ':' => "/", '−' or '–' => "-", ';' => ",", '[' => "(", ']' => ")", _ => c.ToString() };
                if (sign == "=" && i < s.Length && s[i] == '=') i++;
                if (sign is "<" or ">" && i < s.Length && s[i] == '=') { i++; sign += "="; }
                else if (sign == "<" && i < s.Length && s[i] == '>' || sign == "!" && i < s.Length && s[i] == '=') { i++; sign = "<>"; }
                sign = sign switch { "≤" => "<=", "≥" => ">=", "≠" => "<>", _ => sign };
                if (sign == "*" && i < s.Length && s[i] == '*') { i++; sign = "^"; }
                if (sign == "(") calls.Push(_tokens.Count > 0 && _tokens[^1] is { Kind: Kind.Name } n && (Builtin(n.Text) is not null || _isFunction(n.Text)));
                if (sign == ")") calls.TryPop(out _);
                _tokens.Add(new(Kind.Sign, sign, at, space));
            }
            space = false;
        }
        _tokens.Add(new(Kind.End, "", s.Length));
    }

    private static string? Builtin(string name) =>
        Functions.Exists(name) ? name : Functions.Exists(name.ToLowerInvariant()) ? name.ToLowerInvariant() : null;

    private Token Now => _tokens[_i];
    private bool Is(string sign) => Now.Kind == Kind.Sign && Now.Text == sign;
    private bool Take(string sign) { if (!Is(sign)) return false; _i++; return true; }

    private CalcException Wrong() => Now.Kind == Kind.End
        ? new(CalcError.UnexpectedEnd) { Position = Now.At } : new(CalcError.Unexpected, Now.Text) { Position = Now.At };

    // ---------------------------------------------------------------- grammar

    private Statement Line()
    {
        if (Now.Kind == Kind.Name)
        {
            string name = Now.Text;
            if (_tokens[1] is { Kind: Kind.Sign, Text: "=" })
            {
                int start = _i;
                _i = 2;
                var body = Whole();
                // x = cos(x) is an equation, as long as x has no value.
                if (_isVariable(name) || !body.Has(name)) return new Assignment(Allowed(name, _tokens[start].At), body);
                return new Formula(new Equation(new Sym(name), body));
            }
            if (Heading() is { } parameters)
            {
                Allowed(name, 0);
                foreach (string p in parameters) Allowed(p, 0);
                return new Definition(name, parameters, Whole());
            }
        }
        var left = Condition(equals: false);
        if (Take("=")) return new Formula(new Equation(left, Whole()));
        return Now.Kind == Kind.End ? new Formula(left) : throw Wrong();
    }

    private static string Allowed(string name, int at) =>
        Functions.Constants.ContainsKey(name) || Functions.Exists(name) || name == "ans" ? throw new CalcException(CalcError.ReservedName, name) { Position = at } : name;

    /// <summary>f(a, b) = …: the parameters, with the reader moved past the sign; null (and not moved) for anything else.</summary>
    private string[]? Heading()
    {
        int i = 1;
        bool Sign(string s) => _tokens[i].Kind == Kind.Sign && _tokens[i].Text == s && ++i > 0;
        if (Builtin(Now.Text) is not null || !Sign("(")) return null;
        var names = new List<string>();
        do
        {
            if (_tokens[i].Kind != Kind.Name) return null;
            names.Add(_tokens[i++].Text);
        } while (Sign(","));
        if (!Sign(")") || !Sign("=") || names.Distinct().Count() != names.Count) return null;
        _i = i;
        return [.. names];
    }

    private Expr Whole()
    {
        var e = Condition(equals: false);
        return Now.Kind == Kind.End ? e : throw Wrong();
    }

    private bool IsWord(string word) => Now.Kind == Kind.Name && Now.Text.Equals(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>A sum, or comparisons joined with and, or, not. <paramref name="equals"/>: the sign = compares here, it does not make an equation.</summary>
    private Expr Condition(bool equals)
    {
        Work.Tick();
        var any = new List<Expr>();
        do
        {
            var all = new List<Expr>();
            do all.Add(Negated(equals)); while (Word("and"));
            any.Add(all.Count == 1 ? all[0] : Expr.F("and", [.. all]));
        } while (Word("or"));
        return any.Count == 1 ? any[0] : Expr.F("or", [.. any]);

        bool Word(string word) { if (!IsWord(word)) return false; _i++; return true; }
    }

    private Expr Negated(bool equals)
    {
        Work.Tick();
        if (IsWord("not") && _tokens[_i + 1].Text != "(") { _i++; return Expr.F("not", Negated(equals)); }
        var left = Sum();
        var pairs = new List<Expr>();
        while (Now.Kind == Kind.Sign && Functions.Comparisons.Contains(Now.Text) && (equals || Now.Text != "=")) // 0 < x < 1: both
        {
            string sign = Now.Text;
            _i++;
            var right = Sum();
            pairs.Add(Expr.F(sign, left, right));
            left = right;
        }
        return pairs.Count == 0 ? left : pairs.Count == 1 ? pairs[0] : Expr.F("and", [.. pairs]);
    }

    private Expr Sum()
    {
        Work.Tick();
        var terms = new List<Expr>();
        var (first, percent) = Product();
        terms.Add(percent ? Hundredth(first) : first);
        while (Is("+") || Is("-"))
        {
            bool minus = Take("-") || !Take("+");
            (var term, percent) = Product();
            if (percent) // 200 + 10% is 220, as on every calculator
            {
                var before = terms.Count == 1 ? terms[0] : new Add([.. terms]);
                term = before * Hundredth(term);
            }
            terms.Add(minus ? -term : term);
        }
        return terms.Count == 1 ? terms[0] : new Add(terms);
    }

    private static Expr Hundredth(Expr e) => e * Expr.Q(1, 100);

    private (Expr, bool Percent) Product()
    {
        var factors = new List<Expr>();
        var (first, percent) = Unary();
        factors.Add(first);
        void Plain() { if (percent) factors[^1] = Hundredth(factors[^1]); }
        Expr All() => factors.Count == 1 ? factors[0] : new Mul([.. factors]);
        while (true)
        {
            bool divide = Is("/"), written = divide || Is("*"), mod = Is("%") || Now is { Kind: Kind.Name, Text: "mod" } && !(_tokens[_i + 1].Text == "(");
            if (IsWord("and") || IsWord("or")) break;
            if (!written && !mod && !(Now.Kind == Kind.Name || Is("(") || Is("√"))) break;
            Plain();
            if (written || mod) _i++;
            (var next, percent) = Unary();
            if (mod)
            {
                var left = All();
                factors.Clear();
                factors.Add(Expr.F("mod", left, percent ? Hundredth(next) : next));
                percent = false;
            }
            else factors.Add(divide ? new Pow(percent ? Hundredth(next) : next, Expr.N(-1)) : next);
            if (divide) percent = false;
        }
        if (factors.Count > 1) { Plain(); percent = false; }
        return (All(), percent);
    }

    private (Expr, bool Percent) Unary()
    {
        Work.Tick();
        if (Take("+")) return Unary();
        if (Take("-")) { var (e, percent) = Unary(); return (-e, percent); }
        return Power();
    }

    private (Expr, bool Percent) Power()
    {
        var e = Primary();
        while (true)
        {
            if (Take("!")) e = Expr.F("fact", e);
            else if (Take("²")) e = new Pow(e, Expr.N(2));
            else if (Take("³")) e = new Pow(e, Expr.N(3));
            else if (Take("⁻¹")) e = new Pow(e, Expr.N(-1));
            else if (Take("°")) e = Expr.F("°", e);
            // 30deg: keyboards have no °. With a bracket after it, deg is the function.
            else if (Now.Kind == Kind.Name && Now.Text.Equals("deg", StringComparison.OrdinalIgnoreCase) && _tokens[_i + 1].Text != "(") { _i++; e = Expr.F("°", e); }
            else break;
        }
        if (Take("^"))
        {
            var (exponent, percent) = Unary();
            e = new Pow(e, percent ? Hundredth(exponent) : exponent);
        }
        // 10 % 3 is a remainder, 10% a percentage.
        if (Is("%") && _tokens[_i + 1] is var next
            && (!(next.Kind is Kind.Number or Kind.Name || next.Text is "(" or "√") || next.Text.ToLowerInvariant() is "and" or "or")) { _i++; return (e, true); }
        return (e, false);
    }

    private Expr Primary()
    {
        var t = Now;
        if (t.Kind == Kind.Number) { _i++; return new Num(Number.Parse(t.Text)); }
        if (Take("√")) return new Pow(Primary(), Expr.Q(1, 2));
        if (Take("("))
        {
            var e = Condition(equals: true);
            Close();
            return e;
        }
        if (t.Kind != Kind.Name) throw Wrong();
        _i++;
        if (Functions.Constants.ContainsKey(t.Text)) return new Sym(t.Text);
        string? name = _isFunction(t.Text) ? t.Text : _isVariable(t.Text) ? null : Builtin(t.Text);
        if (name is null)
        {
            if (Is("(") && !_isVariable(t.Text) && t.Text.Length > 1) throw new CalcException(CalcError.UnknownFunction, t.Text) { Position = t.At };
            return Functions.Constants.ContainsKey(t.Text.ToLowerInvariant()) && !_isVariable(t.Text) ? new Sym(t.Text.ToLowerInvariant()) : new Sym(t.Text);
        }
        if (name is "random" or "rnd" && !_isFunction(t.Text) && !Is("(")) return Functions.Make(name, []);
        if (!Take("(")) throw new CalcException(CalcError.NeedsBrackets, name) { Position = t.At };
        var args = new List<Expr>();
        bool logic = Functions.Logic.Contains(name);
        if (!Is(")"))
        {
            do
            {
                var a = Condition(logic);
                if (Take("=")) a = new Equation(a, Condition(equals: false));
                args.Add(a);
            } while (Take(","));
        }
        Close();
        try
        {
            if (_isFunction(t.Text)) return new Call(name, args);
            if (args.Count == 0 && name is not ("random" or "rnd")) throw new CalcException(CalcError.ArgumentCount, name, 1);
            return Functions.Make(name, args);
        }
        catch (CalcException ex) when (ex.Position is null) { throw new CalcException(ex.Error, ex.Args) { Position = t.At }; }
    }

    private void Close()
    {
        if (!Take(")") && Now.Kind != Kind.End) throw Wrong();
    }
}
