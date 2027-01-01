# Trout-ulator

A scientific calculator for Windows, Linux and macOS: the keys of a classic one and a console in which whole formulas are
written. Its window is like those of Eel-ditor and Pho-tuna.

- **Calculating**: arithmetic, powers, roots, trigonometry (radians or degrees; `sin(30deg)` in either), hyperbolic functions, logarithms, factorials,
  percentages, averages, random numbers, rounding, gcd, lcm, combinations; the constants pi, tau and e. Fractions are exact: `0.1+0.2-0.3` is 0.
- **Names**: `a = 5`, `f(x) = a*x^2`, and `ans` for the last result.
- **Conditions**: `f(x) = if(x < 0, -x, x^2)`; `and`, `or`, `not`, `0 < x < 1`.
- **Equations**: `x^2 = 4`, `solve(cos(x) = x, 0, 9)`, `solve(a*x = b, x)`.
- **Calculus**: `diff(x^3)`, `diff(x^3, x=2)`, `integral(x*e^x)`, `integral(e^(-x^2), -inf, inf)`.
- **Charts**: `plot(sin(x), x/2)`, `plot(x^2, -3, 3)`; drag, wheel, double click; values under the pointer.
- Languages: Polish, English, Interslavic (Latin and Cyrillic), Neolatino, Folkspraak.

All the mathematics is in this program; no mathematical library is used.

## Running

`build-and-run.bat` builds and starts it (needs the .NET 10 SDK or newer). On other systems:
`dotnet run --project src/TroutUlator.App -c Release`.

## Installers

Each needs the .NET SDK and PowerShell 7, and makes a program that needs no .NET; the version is in `Directory.Build.props`.

| script | result |
|---|---|
| `build-installer.ps1` | Windows: `artifacts/installer/TroutUlator-<version>-setup.exe` (needs Inno Setup 7 or 6) |
| `build-linux.ps1` | Linux: `artifacts/linux/TroutUlator-<version>-linux-x64.tar.gz`, with `install.sh`; `-Runtime linux-arm64` |
| `build-macos.ps1` | macOS: `artifacts/macos/TroutUlator-<version>-osx-arm64.tar.gz`, not notarized; `-Runtime osx-x64` |

The Windows files are signed when a code-signing certificate is in the user's store, otherwise the script says why not. `-Sign` makes
signing required (for releases), `-NoSign` never signs, `-CertThumbprint` chooses among several certificates.

## Keys

| keys | command |
|---|---|
| Enter | calculate |
| ↑ / ↓ | previous / next line |
| Esc | clear the line |
| Ctrl+C (nothing selected), Ctrl+Shift+C | copy the last result |
| Ctrl+L, the button above the keypad | clear the history |
| PgUp / PgDn | scroll the history |
| F1, (?) in the corner | everything that can be typed |
| F4 | chart |

A click on a line or a result of the history writes it at the cursor. An operator at the beginning of a line goes on with `ans`.

In the chart: arrows move, + and − zoom, Home goes back; Ctrl+wheel changes only the width, Shift+wheel only the height.

## License

Copyright (C) Michał Czardybon. Trout-ulator is licensed under the GNU General Public License, version 3 only. See [LICENSE](LICENSE).
