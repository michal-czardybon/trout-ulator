# Design decisions

The requirements are in `trout-ulator.md`. Here is what was decided on the way, and why.

## Structure
- `TroutUlator.Core`: numbers, parser, algebra, calculus, equations. No user interface, no packages. `TroutUlator.App`: the Avalonia window.
- `Session` is the whole calculator without a window: a line in, a `Result` out.
- A formula (`Expr`) never changes after it is made. There is no subtraction and no division in it, only −1 times and the power −1.

## Numbers
- A number is an exact fraction as long as it can be, then a double. Windows' calculator gives 0 for 0.1 + 0.2 − 0.3, so must this one.
- Shown: whole numbers up to 32 digits and decimals that end up to 30, the rest rounded to 15 digits. What is shown can be typed in.
- What is left of a difference after rounding (√2² − 2, sin π) is 0.
- Only real numbers. An odd root of a negative number is real: (−8)^(1/3) = −2.

- `random(a, b)` gives a whole number, both ends included, when the ends are whole (a dice is `random(1, 6)`), otherwise any between them.
  The preview shows `= ?` for it: the number is drawn at Enter.

## Writing
- Multiplication left out binds like a written one: 1/2x is x/2. Brackets open at the end close themselves.
- 200 + 10% is 220, as in Windows' calculator; `10 % 3` with a number after it is a remainder.
- A comma parts arguments; outside the brackets of a function it is a decimal comma. The numeric keypad's separator always writes a point.
- `a = …` gives a value. Any other line with `=` is an equation; `x = cos(x)` too, as long as x has no value.
- Degrees in the radians mode are `30deg`, because keyboards have no °; `30°` is understood too. `deg(x)` is the function that
  turns radians into degrees.
- `log` is decimal, `ln` natural, as on the keys of calculators.
- Radians by default, because charts and derivatives are natural in them; the choice is above the keypad and is remembered.
  In degrees the derivative of sin(x) has the factor pi/180: it is the slope of the chart that is seen.

- Conditions are `if(condition, yes, no)`, as in Excel, not `?:`: the colon already divides. Without the third argument there is no value
  where the condition fails, which cuts a graph. In `if`, `and`, `or`, `not` and in brackets `=` compares; elsewhere it makes an equation.
  `!=` is "not equal", so the equation with a factorial needs a space: `x! = 6`. A function cannot use itself.

## Equations
- Polynomials are solved completely: repeated roots are divided out with exact fractions, the others lie between those of the derivative.
- Other functions are searched for changes of sign and for places where they touch zero: −100…100, then to a million; −10…10
  (−360…360 degrees) for waves, which have solutions without end. The range searched is always written under the answer.
  Two roots closer than a 20 000th of the range can be missed; a range can be given.

## Calculus
- Antiderivatives: table, substitution, parts, quadratics under a fraction or a root. Each one found is differentiated and compared with
  the question at several points, so a wrong formula is not shown. Not every antiderivative that exists is found.
- The command is `integral`; `int` makes one think of whole numbers (the user's remark). `int` is still read, for lines from an older
  history. To cut a number to a whole one: `floor`, `ceil`, `round`.
- With limits: Gauss–Kronrod, halving where the error is biggest. An integral that does not settle is an error, not a number.
- Every line has a limit of 3 s (`Work`), the preview while typing 60 ms: a short text can be an endless calculation.

## Window
- The layout is always the same; a bigger window has a bigger console. So charts have a window of their own.
- The result is shown while the line is typed; an error only after Enter, because an unfinished line is always wrong.
- The keys never take the focus: after a click one can go on typing.
- The history, values and functions come back at the next start.
- Chart colours: eight in a fixed order chosen so that neighbours differ for the colour-blind; so at most eight functions.

## Limits
- No complex numbers, matrices, systems of equations or units. No installer.
- Tried on Windows only.

## Packages
- As in Eel-ditor: an Inno Setup installer for Windows (for one user, no administrator), archives with `install.sh` and an `.app` for the
  others. Each script builds in a folder of its own (`artifacts/build/<system>`), so they can run at the same time.
