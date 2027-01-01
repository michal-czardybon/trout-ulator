using TroutUlator.Core;

namespace TroutUlator.Tests;

public class CoreTests
{
    private static string Say(Session s, string line)
    {
        try
        {
            var r = s.Run(line);
            return r.Solutions is not { } found ? r.Text
                : found.Everywhere ? "all" : string.Join("; ", found.Formulas.Select(f => f.ToString()).Concat(found.Values.Select(v => v.ToString())));
        }
        catch (CalcException ex) { return ex.Error.ToString(); }
    }

    private static string Say(string line, bool degrees = false) => Say(new Session { Degrees = degrees }, line);

    [Theory]
    [InlineData("2+2*2", "6")]
    [InlineData("0.1+0.2-0.3", "0")]
    [InlineData("1/3*3", "1")]
    [InlineData("1/3", "0.333333333333333")]
    [InlineData("2/3", "0.666666666666667")]
    [InlineData("-2^2", "-4")]
    [InlineData("2^3^2", "512")]
    [InlineData("2^-1", "0.5")]
    [InlineData("2^100", "1267650600228229401496703205376")]
    [InlineData("2^200", "1.60693804425899E60")]
    [InlineData("25!", "15511210043330985984000000")]
    [InlineData("200!", "7.88657867364791E374")]
    [InlineData("0.5!", "0.886226925452758")]
    [InlineData("200+10%", "220")]
    [InlineData("200-10%", "180")]
    [InlineData("50*10%", "5")]
    [InlineData("10%", "0.1")]
    [InlineData("10 % 3", "1")]
    [InlineData("-7 mod 3", "2")]
    [InlineData("2pi", "6.28318530717959")]
    [InlineData("tau/pi", "2")]
    [InlineData("ln(e)", "1")]
    [InlineData("1/2(4)", "2")]
    [InlineData("(2)(3)", "6")]
    [InlineData("√16+√(9)", "7")]
    [InlineData("3²+2³", "17")]
    [InlineData("4⁻¹", "0.25")]
    [InlineData("6×7÷2−1", "20")]
    [InlineData("3,5*2", "7")]
    [InlineData("max(2,5)", "5")]
    [InlineData("max(2;5)", "5")]
    [InlineData("1.5e-7", "1.5E-7")]
    [InlineData("2E3", "2000")]
    [InlineData("sqrt(16", "4")]
    [InlineData("sqrt(2)^2-2", "0")]
    [InlineData("cbrt(-8)", "-2")]
    [InlineData("(-8)^(1/3)", "-2")]
    [InlineData("root(32, 5)", "2")]
    [InlineData("power(2, 10)", "1024")]
    [InlineData("if(2 > 1, 10, 20)", "10")]
    [InlineData("if(1 = 2, 10, 20)", "20")]
    [InlineData("IF(1 == 1; 10; 20)", "10")]
    [InlineData("if(0 = 0, 1, 1/0)", "1")]
    [InlineData("if(1 > 2, 5)", "Undefined")]
    [InlineData("if(sqrt(2)^2 = 2, 1, 0)", "1")]
    [InlineData("3 > 2", "1")]
    [InlineData("0 < 5 < 3", "0")]
    [InlineData("3 ≠ 3", "0")]
    [InlineData("3 != 4 and 3 <> 3", "0")]
    [InlineData("1 > 2 or 2 >= 2", "1")]
    [InlineData("(1 > 2 and 1 = 1 or 1 < 2)", "1")]
    [InlineData("not 1 > 2", "1")]
    [InlineData("and(1 < 2, or(3 < 2, not(1 = 2)))", "1")]
    [InlineData("if(1 > 2 or (3 = 3), 7, 8)", "7")]
    [InlineData("if(0.2 > 10% and 1 < 2, 7, 8)", "7")]
    [InlineData("if = 3", "ReservedName")]
    [InlineData("average(2, 3, 7)", "4")]
    [InlineData("avg(1, 2)", "1.5")]
    [InlineData("random(4, 4)", "4")]
    [InlineData("rnd(5)", "ArgumentCount")]
    [InlineData("average()", "ArgumentCount")]
    [InlineData("power(-8, 1/3)", "-2")]
    [InlineData("power(2)", "ArgumentCount")]
    [InlineData("int(x^2, 0, 3)", "9")]
    [InlineData("int = 3", "ReservedName")]
    [InlineData("sin(pi)", "0")]
    [InlineData("cos(pi/2)", "0")]
    [InlineData("sin(30°)", "0.5")]
    [InlineData("sin(30deg)", "0.5")]
    [InlineData("sin(30 deg)+1", "1.5")]
    [InlineData("cos(2*30deg)", "0.5")]
    [InlineData("deg(pi)", "180")]
    [InlineData("2deg(pi)", "360")]
    [InlineData("log(1000)", "3")]
    [InlineData("log(8, 2)", "3")]
    [InlineData("log2(1/8)", "-3")]
    [InlineData("exp(1)-e", "0")]
    [InlineData("gcd(12,18)+lcm(4,6)", "18")]
    [InlineData("ncr(49,6)", "13983816")]
    [InlineData("round(2.345, 2)", "2.35")]
    [InlineData("round(-2.5)", "-3")]
    [InlineData("asinh(0)+atan2(0,1)", "0")]
    [InlineData("1/0", "DivisionByZero")]
    [InlineData("1/sin(pi)", "DivisionByZero")]
    [InlineData("tan(pi/2)", "Undefined")]
    [InlineData("sqrt(-1)", "Undefined")]
    [InlineData("ln(0)", "Undefined")]
    [InlineData("asin(2)", "Undefined")]
    [InlineData("10^400*1.5/10^400", "1.5")]
    [InlineData("e^1000", "TooLarge")]
    [InlineData("9^9^9^9", "TooLarge")]
    [InlineData("2 3", "Unexpected")]
    [InlineData("2+", "UnexpectedEnd")]
    [InlineData("foo(2)", "UnknownFunction")]
    [InlineData("y+1", "UnknownName")]
    [InlineData("sin 3", "NeedsBrackets")]
    [InlineData("sin(1,2)", "ArgumentCount")]
    [InlineData("pi = 3", "ReservedName")]
    [InlineData("1+solve(x=1)", "CommandInside")]
    public void Calculates(string line, string expected) => Assert.Equal(expected, Say(line));

    [Theory]
    [InlineData("sin(30)", "0.5")]
    [InlineData("sin(180)", "0")]
    [InlineData("cos(60)", "0.5")]
    [InlineData("tan(45)", "1")]
    [InlineData("tan(90)", "Undefined")]
    [InlineData("sin(30deg)", "0.5")]
    [InlineData("asin(1)", "90")]
    [InlineData("atan(1)", "45")]
    [InlineData("sin(30°)", "0.5")]
    [InlineData("diff(sin(x))", "pi*cos(x)/180")]
    [InlineData("integral(cos(x), 0, 90)", "57.2957795130823")]
    [InlineData("integral(cos(x))", "180*sin(x)/pi")]
    [InlineData("solve(sin(x)=1/2, 0, 360)", "30; 150")]
    public void CalculatesInDegrees(string line, string expected) => Assert.Equal(expected, Say(line, degrees: true));

    [Fact]
    public void RemembersValuesAndFunctions()
    {
        var s = new Session();
        Assert.Equal("5", Say(s, "a = 5"));
        Assert.Equal("10", Say(s, "ans*2"));
        Assert.Equal("6", Say(s, "a = a+1"));
        Assert.Equal("f(x) = a*x^2", Say(s, "f(x) = a*x^2"));
        Assert.Equal("54", Say(s, "f(3)"));
        Assert.Equal("12*x", Say(s, "diff(f(x))"));
        Assert.Equal("36", Say(s, "diff(f(x), x=3)"));
        Assert.Equal("g(t) = 3*t^2", Say(s, "g(t) = diff(t^3)"));
        Assert.Equal("12", Say(s, "g(2)"));
        Assert.Equal("UnknownName", Say(s, "h(x) = x+q"));
        Assert.Equal("UnknownFunction", Say(s, "hh(x) = hh(x-1)"));
        s.Run("third = 1/3");
        s.Run("root2 = sqrt(2)");
        var other = new Session();
        other.Load(s.Save());
        Assert.Equal("1", Say(other, "third*3"));
        Assert.Equal("0", Say(other, "root2^2-2"));
        Assert.Equal("54", Say(other, "f(3)"));
        Assert.Equal(1.0 / 3 + 1, s.Run("third+1", keep: false).Value.Value, 15);
        Assert.Equal(Math.Sqrt(2), s.Answer!.Value.Value, 15);
    }

    [Theory]
    [InlineData("diff(x^3)", "3*x^2")]
    [InlineData("diff(5)", "0")]
    [InlineData("diff(power(x, 3))", "3*x^2")]
    [InlineData("diff(sin(x)^2)", "2*cos(x)*sin(x)")]
    [InlineData("diff(ln(x))", "1/x")]
    [InlineData("diff(x^x)", "x^x*(ln(x) + 1)")]
    [InlineData("diff(e^(2x))", "2*e^(2*x)")]
    [InlineData("diff(sqrt(x))", "1/(2*sqrt(x))")]
    [InlineData("diff(x^5, x, 2)", "20*x^3")]
    [InlineData("diff(x/(x+1))", "1/(x + 1)^2|1/(x + 1) - x/(x + 1)^2|-x/(x + 1)^2 + 1/(x + 1)")]
    [InlineData("diff(floor(x))", "CannotDifferentiate")]
    [InlineData("diff(integral(t^2, t, 0, x), x)", "x^2")]
    [InlineData("integral(x^2)", "x^3/3")]
    [InlineData("integral(1/x)", "ln(abs(x))")]
    [InlineData("integral(sin(x))", "-cos(x)")]
    [InlineData("integral(x*e^x)", "x*e^x - e^x")]
    [InlineData("integral(ln(x))", "x*ln(x) - x")]
    [InlineData("integral(x*e^(x^2))", "e^(x^2)/2")]
    [InlineData("integral(1/(1+x^2))", "atan(x)")]
    [InlineData("integral(1/sqrt(1-x^2))", "asin(x)")]
    [InlineData("integral(e^(-x^2))", "CannotIntegrate")]
    [InlineData("integral(x^2, 0, 3)", "9")]
    [InlineData("integral(e^(-x^2), -inf, inf)", "1.77245385090552")]
    [InlineData("integral(1/sqrt(x), 0, 1)", "2")]
    [InlineData("integral(1/x, 0, 1)", "IntegralFails")]
    [InlineData("integral(1/x, -1, 1)", "IntegralFails")]
    [InlineData("integral(sin(x), -pi, pi)", "0")]
    [InlineData("integral(ln(abs(x)), -1, 1)", "-2")]
    [InlineData("integral(x*y, y, 0, 1)", "UnknownName")]
    [InlineData("integral(integral(x*y, y, 0, 1), x, 0, 1)", "0.25")]
    public void Calculus(string line, string expected) => Assert.Contains(Say(line), expected.Split('|'));

    /// <summary>A found antiderivative is checked by the program itself; here only that one is found.</summary>
    [Theory]
    [InlineData("x^2*sin(3x)")]
    [InlineData("sin(x)^2")]
    [InlineData("sin(x)^3")]
    [InlineData("cos(x)^4")]
    [InlineData("sin(x)*cos(x)")]
    [InlineData("tan(x)")]
    [InlineData("1/cos(x)")]
    [InlineData("e^(2x)*cos(3x)")]
    [InlineData("ln(x)/x")]
    [InlineData("ln(x)^2")]
    [InlineData("x^2*ln(x)")]
    [InlineData("x*atan(x)")]
    [InlineData("(2x+3)/(x^2+x+1)")]
    [InlineData("1/(x^2-1)")]
    [InlineData("x^3/(x+2)")]
    [InlineData("1/(x^2+2x+1)")]
    [InlineData("sqrt(4-x^2)")]
    [InlineData("sqrt(x^2+1)")]
    [InlineData("x*sqrt(x+1)")]
    [InlineData("x/sqrt(1+x^2)")]
    [InlineData("(x+1)^2/x")]
    [InlineData("2^x")]
    [InlineData("e^x/(1+e^x)")]
    [InlineData("1/(x*ln(x))")]
    [InlineData("a*x^2+b*x")]
    public void FindsAntiderivatives(string f)
    {
        Assert.NotEqual("CannotIntegrate", Say($"integral({f}, x)"));
        Assert.NotEqual("CannotIntegrate", Say($"integral({f}, x)", degrees: true));
    }

    [Theory]
    [InlineData("2x+1=5", "2")]
    [InlineData("x^2=4", "-2; 2")]
    [InlineData("x^2=2", "-1.4142135623731; 1.4142135623731")]
    [InlineData("x^2+1E9x+1=0", "-1000000000; -1E-9")]
    [InlineData("x^2-x-1=0", "-0.618033988749895; 1.61803398874989")]
    [InlineData("x^2+1=0", "")]
    [InlineData("x^2-2x+1=0", "1")]
    [InlineData("solve(x^3-6x^2+11x-6)", "1; 2; 3")]
    [InlineData("solve((x-1)^3*(3x+2)^2)", "-0.666666666666667; 1")]
    [InlineData("solve(x^5-x-1)", "1.16730397826142")]
    [InlineData("solve(x^3=2)", "1.25992104989487")]
    [InlineData("x = cos(x)", "0.739085133215161")]
    [InlineData("e^x=5", "1.6094379124341")]
    [InlineData("ln(x)=10", "22026.4657948067")]
    [InlineData("1/x=0", "")]
    [InlineData("sqrt(x)=0", "0")]
    [InlineData("sqrt(x)=3", "9")]
    [InlineData("abs(x-1.2345)=0", "1.2345")]
    [InlineData("(e^x-2)^2=0", "0.693147180559945")]
    [InlineData("floor(x)=0.5", "")]
    [InlineData("tan(x)=0", "-9.42477796076938; -6.28318530717959; -3.14159265358979; 0; 3.14159265358979; 6.28318530717959; 9.42477796076938")]
    [InlineData("solve(sin(x)=0, 1, 4)", "3.14159265358979")]
    [InlineData("x=x+0", "all")]
    [InlineData("abs(x)+x=0", "all")]
    [InlineData("solve(a*x+b=0, x)", "-b/a")]
    [InlineData("solve(a*x^2=c, x)", "-sqrt(a*c)/a; sqrt(a*c)/a")]
    [InlineData("a+b=1", "WhichVariable")]
    [InlineData("x+1/x=2.5", "0.5; 2")]
    public void Solves(string line, string expected) => Assert.Equal(expected, Say(line));

    [Fact]
    public void ConditionsWorkInFunctions()
    {
        var s = new Session();
        Assert.Equal("f(x) = if(x < 0, -x, x^2)", Say(s, "f(x) = if(x < 0, -x, x^2)"));
        Assert.Equal("3; 9; 0", string.Join("; ", Say(s, "f(-3)"), Say(s, "f(3)"), Say(s, "f(0)")));
        Assert.Equal("if(x < 0, -1, 2*x)", Say(s, "diff(f(x))"));
        Assert.Equal("6", Say(s, "diff(f(x), x=3)"));
        Assert.Equal("-4; 2", Say(s, "solve(f(x) = 4)"));
        Assert.Equal("0.833333333333333", Say(s, "integral(f(x), -1, 1)"));
        Assert.Equal("2", Say(s, "integral(if(x < 1, 0, 1), 0, 3)"));
        Say(s, "g(x) = if(x = 0, 1, sin(x)/x)");
        Assert.Equal("1", Say(s, "g(0)"));
        Say(s, "tax(x) = if(x <= 100, 0, if(x <= 200, (x-100)*10%, 10+(x-200)*20%))");
        Assert.Equal("0; 5; 30", string.Join("; ", Say(s, "tax(50)"), Say(s, "tax(150)"), Say(s, "tax(300)")));
        Say(s, "h(x) = (x = 2)");
        Assert.Equal("1", Say(s, "h(2)"));
        var other = new Session(); // the next start of the program
        other.Load(s.Save());
        Assert.Equal("5; 3; 1; 1", string.Join("; ", Say(other, "tax(150)"), Say(other, "f(-3)"), Say(other, "h(2)"), Say(other, "g(0)")));
        var plot = s.ReadPlot("if(x > 0 and x < 2, 5)").Curves[0].Function;
        Assert.Equal(5, plot(1));
        Assert.Equal(double.NaN, plot(3));
    }

    [Fact]
    public void DrawsNumbers()
    {
        var s = new Session();
        var dice = Enumerable.Range(0, 600).Select(_ => s.Run("random(1, 6)").Value.Value).ToList();
        Assert.Equal([1, 2, 3, 4, 5, 6], dice.Distinct().Order());
        foreach (string line in new[] { "random()", "rnd()", "rnd", "random(0.5, 0.9)" })
        {
            var many = Enumerable.Range(0, 50).Select(_ => s.Run(line)).ToList();
            Assert.All(many, r => Assert.True(r.IsRandom && r.Value.Value is >= 0 and < 1));
            Assert.True(many.Select(r => r.Value.Value).Distinct().Count() > 40);
        }
        s.Run("f(x) = x - x");
        var once = s.Run("f(random())");
        Assert.Equal("0", once.Text); // one draw for both places
        Assert.True(once.IsRandom);
        s.Run("g(x) = x + random(1, 100)");
        Assert.True(Enumerable.Range(0, 50).Select(_ => s.Run("g(0)").Text).Distinct().Count() > 5);
        s.Run("a = random()");
        Assert.Equal(s.Run("a").Text, s.Run("a").Text); // a value once given stays
        Assert.False(s.Run("a").IsRandom);
    }

    [Fact]
    public void Plots()
    {
        var p = new Session().Run("plot(sin(x), y = x^2, -1, 2pi)").Plot!;
        Assert.Equal(["sin(x)", "x^2"], p.Curves.Select(c => c.Label));
        Assert.Equal((-1, 2 * Math.PI), p.Range);
        Assert.Equal(9, p.Curves[1].Function(3));
        Assert.Equal(double.NaN, new Session().ReadPlot("sqrt(x)").Curves[0].Function(-1));
    }

    /// <summary>Short lines that would take for ever, or too deep, end with an error soon.</summary>
    [Fact]
    public void NothingHangs()
    {
        var s = new Session { Limit = TimeSpan.FromSeconds(1) };
        s.Run("f(x) = sin(x+x^2)*cos(x-x^3)");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal("TooComplex", Say(s, "diff(" + string.Concat(Enumerable.Repeat("f(", 30)) + "x" + new string(')', 31)));
        Assert.Equal("TooComplex", Say(s, new string('(', 100000) + "1"));
        Assert.Equal("100001", Say(s, "1" + string.Concat(Enumerable.Repeat("+1", 100000))));
        Say(s, "1000!^1000!");
        Say(s, "solve(integral(integral(integral(sin(x*y*z*t), z, 0, 9), y, 0, 9), t, 0, x) = 1)");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(12), watch.Elapsed.ToString());
    }

    [Theory]
    [InlineData("x - (y - 1)")]
    [InlineData("2^(x + 1)/(3*x)")]
    [InlineData("-(x + 1)^2")]
    [InlineData("(-x)^(1/2)")]
    [InlineData("x^(-1/2)*3")]
    [InlineData("(x^2)^y")]
    [InlineData("-x^2*(-3)")]
    [InlineData("(1/3)^x")]
    [InlineData("2*(x < 1) + abs((x = 2))")]
    [InlineData("if(x = 1 or not(0 < x < 1), 2, x)")]
    [InlineData("1E-9*x")]
    public void AFormulaReadsBackTheSame(string text)
    {
        static Expr Read(string t) => Algebra.Simplify(((Formula)Parser.Parse(t, _ => false, _ => false)).Body, false);
        var e = Read(text);
        Assert.Equal(e.Key, Read(e.ToString()).Key);
        Assert.Equal(e.Key, Read(e.Key).Key);
    }
}
