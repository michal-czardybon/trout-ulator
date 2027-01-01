using System.Globalization;
using System.Numerics;

namespace TroutUlator.Core;

/// <summary>
/// A fraction of whole numbers of any size for as long as the calculation allows it, a double after that. So 0.1 + 0.2 − 0.3 is 0,
/// 1/3·3 is 1 and 30! has all its digits, while sin(1) costs what it always did.
/// </summary>
public readonly struct Number
{
    /// <summary>An exact result longer than this becomes a double.</summary>
    private const int MaxBits = 16384;

    private readonly BigInteger _n, _d; // _d is 0 in an inexact number
    private readonly double _value;

    private Number(BigInteger n, BigInteger d, double value) => (_n, _d, _value) = (n, d, value);

    public static readonly Number Zero = 0, One = 1;

    public bool IsExact => !_d.IsZero;
    public double Value => _value;
    public BigInteger Numerator => _n;
    public BigInteger Denominator => _d;
    public bool IsInteger => IsExact ? _d.IsOne : double.IsInteger(_value);
    public bool IsZero => IsExact ? _n.IsZero : _value == 0;
    public bool IsOne => IsExact && _n.IsOne && _d.IsOne;
    public int Sign => IsExact ? _n.Sign : double.IsNaN(_value) ? 0 : Math.Sign(_value);

    public static implicit operator Number(int i) => new(i, BigInteger.One, i);

    public static Number Inexact(double d) => new(default, default, d);

    /// <summary>The fraction a double stands for, to the last bit.</summary>
    public static Number ExactOf(double d)
    {
        if (!double.IsFinite(d)) return Inexact(d);
        long bits = BitConverter.DoubleToInt64Bits(d);
        int exponent = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFF;
        if (exponent == 0) exponent++; else mantissa |= 1L << 52;
        exponent -= 1075;
        var n = new BigInteger(bits < 0 ? -mantissa : mantissa);
        return exponent >= 0 ? Fraction(n << exponent, 1) : Fraction(n, BigInteger.One << -exponent);
    }

    public static Number Fraction(BigInteger n, BigInteger d)
    {
        if (d.IsZero) throw new CalcException(CalcError.DivisionByZero);
        if (d.Sign < 0) (n, d) = (-n, -d);
        var g = BigInteger.GreatestCommonDivisor(n, d);
        if (!g.IsOne) (n, d) = (n / g, d / g);
        double value = ToDouble(n, d);
        return n.GetBitLength() > MaxBits || d.GetBitLength() > MaxBits ? Checked(value) : new(n, d, value);
    }

    private static double ToDouble(BigInteger n, BigInteger d)
    {
        long bn = n.GetBitLength(), bd = d.GetBitLength();
        if (bn <= 53 && bd <= 53) return (double)(long)n / (long)d;
        // A quotient of 62 or 63 bits, then the power of two.
        int shift = (int)(62 - (bn - bd));
        var q = shift >= 0 ? (BigInteger.Abs(n) << shift) / d : BigInteger.Abs(n) / (d << -shift);
        double r = Math.ScaleB((double)(ulong)q, -shift);
        return n.Sign < 0 ? -r : r;
    }

    private static Number Checked(double d) =>
        double.IsNaN(d) ? throw new CalcException(CalcError.Undefined) : double.IsInfinity(d) ? throw new CalcException(CalcError.TooLarge) : Inexact(d);

    private static Number Checked(double d, Number a, Number b) =>
        double.IsInfinity(d) && (double.IsInfinity(a._value) || double.IsInfinity(b._value)) && !(a.IsExact && b.IsExact) ? Inexact(d) : Checked(d);

    public static Number operator -(Number a) => a.IsExact ? new(-a._n, a._d, -a._value) : Inexact(-a._value);

    public static Number operator +(Number a, Number b)
    {
        if (a.IsExact && b.IsExact) return Fraction(a._n * b._d + b._n * a._d, a._d * b._d);
        double s = a._value + b._value;
        // What is left of two equal numbers after rounding: √2² − 2 is 0, not 4E-16.
        if (Math.Abs(s) < 1e-15 * Math.Max(Math.Abs(a._value), Math.Abs(b._value)) && double.IsFinite(s)) s = 0;
        return Checked(s, a, b);
    }

    public static Number operator -(Number a, Number b) => a + -b;

    public static Number operator *(Number a, Number b) =>
        a.IsExact && b.IsExact ? Fraction(a._n * b._n, a._d * b._d) : Checked(a._value * b._value, a, b);

    public static Number operator /(Number a, Number b) =>
        b.IsZero ? throw new CalcException(CalcError.DivisionByZero)
        : a.IsExact && b.IsExact ? Fraction(a._n * b._d, a._d * b._n) : Checked(a._value / b._value, a, b);

    public static int Compare(Number a, Number b) =>
        a.IsExact && b.IsExact ? (a._n * b._d).CompareTo(b._n * a._d) : a._value.CompareTo(b._value);

    public static Number Abs(Number a) => a.Sign < 0 ? -a : a;

    public static Number Floor(Number a)
    {
        if (!a.IsExact) return Inexact(Math.Floor(a._value));
        var q = BigInteger.DivRem(a._n, a._d, out var r);
        return Fraction(r.Sign < 0 ? q - 1 : q, 1);
    }

    public static Number Pow(Number a, Number b)
    {
        if (b.IsZero) return One;
        if (a.IsZero) return b.Sign > 0 ? Zero : throw new CalcException(CalcError.DivisionByZero);
        if (b.IsExact && b._d.IsOne && a.IsExact && BigInteger.Abs(b._n) <= MaxBits
            && Math.Max(a._n.GetBitLength(), a._d.GetBitLength()) * (double)BigInteger.Abs(b._n) <= 2 * MaxBits)
        {
            int k = (int)BigInteger.Abs(b._n);
            var (n, d) = (BigInteger.Pow(a._n, k), BigInteger.Pow(a._d, k));
            return b.Sign > 0 ? Fraction(n, d) : Fraction(d, n);
        }
        if (b.IsExact && !b._d.IsOne && b._d <= 64 && a.IsExact && (a.Sign > 0 || !b._d.IsEven)
            && Root(BigInteger.Abs(a._n), (int)b._d) is { } rn && Root(a._d, (int)b._d) is { } rd)
            return Pow(Fraction(a.Sign < 0 ? -rn : rn, rd), Fraction(b._n, 1));
        return Checked(Power(a._value, b), a, b);
    }

    /// <summary>A power of a double. The odd roots of negative numbers are real: (−8)^(1/3) = −2.</summary>
    public static double Power(double a, Number b)
    {
        if (b.IsExact && !b._d.IsOne)
        {
            if (b._d == 2 && b._n.IsOne) return Math.Sqrt(a);
            if (b._d == 3 && b._n.IsOne) return Math.Cbrt(a);
            if (a < 0 && !b._d.IsEven && b._d < 100) return b._n.IsEven ? Math.Pow(-a, b._value) : -Math.Pow(-a, b._value);
        }
        return Math.Pow(a, b._value);
    }

    /// <summary>The whole root, or null when there is none.</summary>
    private static BigInteger? Root(BigInteger a, int k)
    {
        if (a.IsZero || a.IsOne) return a;
        var x = BigInteger.One << (int)((a.GetBitLength() + k - 1) / k); // not less than the root
        while (true)
        {
            var y = ((k - 1) * x + a / BigInteger.Pow(x, k - 1)) / k;
            if (y >= x) return BigInteger.Pow(x, k) == a ? x : null;
            x = y;
        }
    }

    public static Number Parse(string digits)
    {
        int e = digits.IndexOfAny(['e', 'E']);
        int exponent = 0;
        if (e >= 0)
        {
            if (!int.TryParse(digits.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent) || Math.Abs(exponent) > 4000)
                throw new CalcException(CalcError.TooLarge);
            digits = digits[..e];
        }
        int point = digits.IndexOf('.');
        if (point >= 0) { exponent -= digits.Length - point - 1; digits = digits.Remove(point, 1); }
        if (digits.Length > 4000) throw new CalcException(CalcError.TooLarge);
        var n = BigInteger.Parse("0" + digits, CultureInfo.InvariantCulture);
        return exponent >= 0 ? Fraction(n * BigInteger.Pow(10, exponent), 1) : Fraction(n, BigInteger.Pow(10, -exponent));
    }

    // ---------------------------------------------------------------- text

    /// <summary>Whole numbers up to 32 digits and short decimals in full, the rest rounded to 15 digits. Can be typed in again.</summary>
    public override string ToString()
    {
        if (IsZero) return "0";
        if (IsExact)
        {
            if (_d.IsOne && BigInteger.Abs(_n) is var whole && whole.GetBitLength() < 110 && whole.ToString(CultureInfo.InvariantCulture) is { Length: <= 32 }) return _n.ToString(CultureInfo.InvariantCulture);
            if (!_d.IsOne && Terminating() is { } text) return text;
            return Rounded(15);
        }
        if (double.IsInfinity(_value)) return _value > 0 ? "inf" : "-inf";
        string r = Math.Abs(_value).ToString("E14", CultureInfo.InvariantCulture);
        int e = r.IndexOf('E');
        return Place(_value < 0, r[..e].Replace(".", ""), int.Parse(r.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
    }

    /// <summary>The fraction, for the short ones that are not decimals: 7/12.</summary>
    public string? FractionText => IsExact && !_d.IsOne && _d <= 10000 && BigInteger.Abs(_n) < 1_000_000 ? $"{_n}/{_d}" : null;

    private string? Terminating()
    {
        if (_d.GetBitLength() > 100) return null;
        var power = BigInteger.One;
        for (int k = 1; k <= 30; k++)
        {
            power *= 10;
            if (!(power % _d).IsZero) continue;
            string s = (BigInteger.Abs(_n) * power / _d).ToString(CultureInfo.InvariantCulture);
            return s.Length <= 30 ? Place(_n.Sign < 0, s, s.Length - 1 - k) : null;
        }
        return null;
    }

    private string Rounded(int digits)
    {
        var n = BigInteger.Abs(_n);
        int e = (int)Math.Floor(BigInteger.Log10(n) - BigInteger.Log10(_d));
        while (true)
        {
            int shift = digits - 1 - e;
            var (a, b) = shift >= 0 ? (n * BigInteger.Pow(10, shift), _d) : (n, _d * BigInteger.Pow(10, -shift));
            string s = ((2 * a + b) / (2 * b)).ToString(CultureInfo.InvariantCulture);
            if (s.Length == digits) return Place(_n.Sign < 0, s, e);
            e += s.Length > digits ? 1 : -1; // the logarithm was off by one, or 999.9 was rounded up
        }
    }

    /// <summary>Digits with the point after the first one, times 10^e, as a person would write them.</summary>
    private static string Place(bool negative, string digits, int e)
    {
        digits = digits.TrimEnd('0');
        if (digits.Length == 0) return "0";
        string s = e is >= 16 or < -6 ? digits[..1] + (digits.Length > 1 ? "." + digits[1..] : "") + "E" + e.ToString(CultureInfo.InvariantCulture)
            : e < 0 ? "0." + new string('0', -e - 1) + digits
            : digits.Length <= e + 1 ? digits.PadRight(e + 1, '0')
            : digits[..(e + 1)] + "." + digits[(e + 1)..];
        return negative ? "-" + s : s;
    }
}
