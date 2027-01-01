using Avalonia;
using Avalonia.Controls;

namespace TroutUlator.App.Views;

/// <summary>
/// The keys: seven rows of eight, always the same whatever the size of the window. A key writes into the line, as if typed;
/// its tooltip is an example of what it writes.
/// </summary>
public sealed class Keypad : Grid
{
    /// <summary>A text for the line.</summary>
    public event Action<string>? Typed;
    /// <summary>"clear", "back", "sign" or "enter".</summary>
    public event Action<string>? Pressed;

    // The label, what it writes (or !command), the class, the tooltip.
    internal static readonly (string Label, string Action, string Class, string Tip)[] Keys =
    [
        ("x", "x", "", "x"), ("a = b", "=", "", "x^2 = 4"), (",", ",", "", "log(8, 2)"), ("d/dx", "diff(", "", "diff(x^3)"),
        ("∫", "integral(", "", "integral(x^2)   integral(x^2, 0, 1)"), ("solve", "solve(", "", "solve(x^2 = 4)"), ("plot", "plot(", "", "plot(sin(x), x/2)"), ("ans", "ans", "", "ans"),

        ("sin", "sin(", "", "sin(x)"), ("cos", "cos(", "", "cos(x)"), ("tan", "tan(", "", "tan(x)"), ("π", "pi", "", "pi"),
        ("(", "(", "operator", "("), (")", ")", "operator", ")"), ("C", "!clear", "operator", "Esc"), ("⌫", "!back", "operator", "Backspace"),

        ("sin⁻¹", "asin(", "", "asin(x)"), ("cos⁻¹", "acos(", "", "acos(x)"), ("tan⁻¹", "atan(", "", "atan(x)"), ("τ", "tau", "", "tau = 2*pi"),
        ("±", "!sign", "operator", "-(…)"), ("EXP", "E", "operator", "1.5E-7"), ("%", "%", "operator", "200 + 10%"), ("÷", "/", "operator", "/"),

        ("sinh", "sinh(", "", "sinh(x)"), ("cosh", "cosh(", "", "cosh(x)"), ("tanh", "tanh(", "", "tanh(x)"), ("e", "e", "", "e"),
        ("7", "7", "digit", ""), ("8", "8", "digit", ""), ("9", "9", "digit", ""), ("×", "*", "operator", "*"),

        ("x²", "^2", "", "x^2"), ("xʸ", "^", "", "x^y   power(x, y)"), ("1/x", "^-1", "", "x^-1"), ("n!", "!", "", "n!"),
        ("4", "4", "digit", ""), ("5", "5", "digit", ""), ("6", "6", "digit", ""), ("−", "-", "operator", "-"),

        ("√", "sqrt(", "", "sqrt(x)"), ("∛", "cbrt(", "", "cbrt(x)"), ("ⁿ√x", "root(", "", "root(x, n)"), ("|x|", "abs(", "", "abs(x)"),
        ("1", "1", "digit", ""), ("2", "2", "digit", ""), ("3", "3", "digit", ""), ("+", "+", "operator", "+"),

        ("eˣ", "e^", "", "e^x"), ("10ˣ", "10^", "", "10^x"), ("ln", "ln(", "", "ln(x)"), ("log", "log(", "", "log(x)   log(x, b)"),
        ("0", "0", "digit", ""), (".", ".", "digit", ""), ("=", "!enter", "operator enter", "Enter"),
    ];

    public Keypad()
    {
        ColumnDefinitions = new("*,*,*,*,*,*,*,*");
        RowDefinitions = new("30,36,36,36,36,36,36");
        for (int i = 0; i < Keys.Length; i++)
        {
            var (label, action, look, tip) = Keys[i];
            var key = new Button { Content = label };
            key.Classes.Add("key");
            foreach (string c in look.Split(' ', StringSplitOptions.RemoveEmptyEntries)) key.Classes.Add(c);
            if (tip.Length > 0) ToolTip.SetTip(key, tip);
            key.Click += (_, _) => { if (action.Length > 1 && action[0] == '!') Pressed?.Invoke(action[1..]); else Typed?.Invoke(action); };
            SetRow(key, i / 8);
            SetColumn(key, i % 8);
            if (i == Keys.Length - 1) SetColumnSpan(key, 2);
            Children.Add(key);
        }
    }
}
