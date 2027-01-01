namespace TroutUlator.Core;

/// <summary>
/// The value of an integral: Gauss–Kronrod (7, 15 points), halving the worst part until the error is small. The ends are never
/// touched, so 1/√x from 0 works; an infinite range is mapped onto a finite one.
/// </summary>
internal static class Quadrature
{
    private static readonly double[] X =
        [0.991455371120812639, 0.949107912342758525, 0.864864423359769073, 0.741531185599394440, 0.586087235467691130, 0.405845151377397167, 0.207784955007898468, 0];
    private static readonly double[] K =
        [0.0229353220105292250, 0.0630920926299785533, 0.104790010322250184, 0.140653259715525919, 0.169004726639267903, 0.190350578064785410, 0.204432940075298892, 0.209482141084727828];
    private static readonly double[] G = [0.129484966168869693, 0.279705391489276668, 0.381830050505118945, 0.417959183673469388];

    private const int MaxParts = 3000;

    public static double Integrate(Func<double, double> f, double a, double b)
    {
        if (double.IsNaN(a) || double.IsNaN(b)) throw new CalcException(CalcError.Undefined);
        if (a == b) return 0;
        if (a > b) return -Integrate(f, b, a);
        if (double.IsInfinity(a) && double.IsInfinity(b)) return Finite(t => f(t / (1 - t * t)) * (1 + t * t) / ((1 - t * t) * (1 - t * t)), -1, 1);
        if (double.IsInfinity(b)) return Finite(t => f(a + t / (1 - t)) / ((1 - t) * (1 - t)), 0, 1);
        if (double.IsInfinity(a)) return Finite(t => f(b - t / (1 - t)) / ((1 - t) * (1 - t)), 0, 1);
        return Finite(f, a, b);
    }

    private static double Finite(Func<double, double> f, double a, double b)
    {
        var parts = new PriorityQueue<(double A, double B, double I, double Abs, double Error), double>();
        void Put(double p, double q)
        {
            var (i, abs, error) = Rule(f, p, q);
            parts.Enqueue((p, q, i, abs, error), -error);
        }
        var cuts = Enumerable.Range(0, 11).Select(i => i == 10 ? b : a + (b - a) * i / 10).ToList();
        if (a < 0 && b > 0) cuts.Add(0); // where functions most often have a corner or a gap
        cuts = [.. cuts.Distinct().Order()];
        for (int i = 1; i < cuts.Count; i++) Put(cuts[i - 1], cuts[i]);

        while (true)
        {
            double error = 0, abs = 0;
            bool check = parts.Count < 64 || parts.Count % 16 == 0 || parts.Count >= MaxParts; // adding all up at each step would cost the most
            if (check)
            {
                foreach (var (p, _) in parts.UnorderedItems) { error += p.Error; abs += p.Abs; }
                bool last = parts.Count >= MaxParts;
                // At first to the last digit shown (a step inside needs some 50 cuts for it), later to what can be had.
                if (error <= (last ? 1e-8 : parts.Count >= 300 ? 1e-13 : 1e-15) * abs || error == 0)
                {
                    double sum = parts.UnorderedItems.Select(p => p.Element.I).OrderBy(Math.Abs).Sum();
                    return Math.Abs(sum) < 1e-14 * abs ? 0 : sum; // the halves of an odd function
                }
                if (last) throw new CalcException(CalcError.IntegralFails);
                Work.Check();
            }
            var worst = parts.Dequeue();
            double middle = worst.A + (worst.B - worst.A) / 2;
            if (middle <= worst.A || middle >= worst.B || worst.B - worst.A < 1e-300)
            {
                if (!double.IsFinite(worst.Error)) throw new CalcException(CalcError.IntegralFails);
                parts.Enqueue(worst with { Error = worst.Error > 1e-10 * abs ? throw new CalcException(CalcError.IntegralFails) : 0 }, 0);
                continue;
            }
            Put(worst.A, middle);
            Put(middle, worst.B);
        }
    }

    private static (double I, double Abs, double Error) Rule(Func<double, double> f, double a, double b)
    {
        Work.Tick();
        double c = (a + b) / 2, h = (b - a) / 2, mid = f(c);
        double k = mid * K[7], g = mid * G[3], abs = Math.Abs(mid) * K[7];
        for (int i = 0; i < 7; i++)
        {
            double p = f(c - h * X[i]), q = f(c + h * X[i]);
            k += K[i] * (p + q);
            abs += K[i] * (Math.Abs(p) + Math.Abs(q));
            if (i % 2 == 1) g += G[i / 2] * (p + q);
        }
        if (!double.IsFinite(k)) return (0, 0, double.PositiveInfinity); // a hole: cut it until it lies on an end
        double error = Math.Abs(k - g) * h;
        if (error <= 2e-15 * abs * h) error = 0; // only rounding is left
        return (k * h, abs * h, error);
    }
}
