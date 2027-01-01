using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace TroutUlator.Core;

/// <summary>What can go wrong in a calculation. The app has a text <c>Error.&lt;name&gt;</c> for each.</summary>
public enum CalcError
{
    Unexpected, UnexpectedEnd, UnknownName, UnknownFunction, NeedsBrackets, ArgumentCount, ReservedName, EqualsInside, CommandInside,
    DivisionByZero, Undefined, TooLarge, TooComplex, WhichVariable, VariableWanted, CannotDifferentiate, CannotIntegrate, IntegralFails,
}

public sealed class CalcException(CalcError error, params object[] args) : Exception($"{error} {string.Join(", ", args)}")
{
    public CalcError Error { get; } = error;
    public object[] Args { get; } = args;
    /// <summary>The place in the text, when the error is in how it is written.</summary>
    public int? Position { get; init; }
}

/// <summary>
/// A limit of time for one calculation, kept per thread. <b>Why:</b> f(x) = f's body twice, nested ten times, is a short text
/// and an endless calculation; the window must not hang on it.
/// </summary>
internal static class Work
{
    [ThreadStatic] private static long _end;
    [ThreadStatic] private static int _ticks;

    public static T Within<T>(TimeSpan limit, Func<T> work)
    {
        long before = _end;
        _end = Stopwatch.GetTimestamp() + (long)(limit.TotalSeconds * Stopwatch.Frequency);
        try { return work(); }
        finally { _end = before; }
    }

    public static void Tick()
    {
        if ((++_ticks & 255) == 0) Check();
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw new CalcException(CalcError.TooComplex);
    }

    public static void Check()
    {
        if (_end != 0 && Stopwatch.GetTimestamp() > _end) throw new CalcException(CalcError.TooComplex);
    }
}
