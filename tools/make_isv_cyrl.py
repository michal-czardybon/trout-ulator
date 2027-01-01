"""Generates src/TroutUlator.App/Lang/isv-Cyrl.json (Interslavic in Cyrillic) from isv.json.

Run: py tools/make_isv_cyrl.py
isv.json stays the source of truth: edit it, then regenerate. The letter table is the official Interslavic
Cyrillic alphabet. Formulas, names of
keys and placeholders stay in Latin letters.
"""
import json
import pathlib
import re

LANG = pathlib.Path(__file__).resolve().parent.parent / "src" / "TroutUlator.App" / "Lang"

PAIRS = ("dž=дж lj=љ nj=њ ě=є y=ы j=ј č=ч š=ш ž=ж a=а b=б v=в g=г d=д e=е z=з i=и k=к l=л m=м n=н o=о p=п r=р s=с "
         "t=т u=у f=ф h=х c=ц ć=ћ đ=ђ ę=ѧ ų=ѫ ȯ=ъ å=а ė=е ĺ=љ ľ=љ ń=њ ŕ=р ť=т ď=д ś=с ź=з").split()
TABLE = dict(p.split("=") for p in PAIRS)
MAXLEN = max(len(k) for k in TABLE)

# Kept in Latin letters: placeholders, escapes, key chords, formulas, product names.
PROTECTED = re.compile(r"""
    \{+[^}]*\}+
  | \b(?:integral|solve)\([^)]*\)
  | 1/2x | x/2 | f\(3\) | \(x\)
  | \b(?:F1|inf)\b
  | \b[xbn]\b
  | ^e\b
  | \b(?:Ctrl|Shift|Enter|OK)\b
  | Trout-ulator
""", re.X)


def convert(text: str) -> str:
    out, i = [], 0
    while i < len(text):
        for n in range(min(MAXLEN, len(text) - i), 0, -1):
            chunk = text[i:i + n]
            cyr = TABLE.get(chunk.lower())
            if cyr is None:
                continue
            letters = [c for c in chunk if c.isalpha()]
            if letters and letters[0].isupper():
                nxt = text[i + n] if i + n < len(text) else ""
                prev = text[i - 1] if i > 0 else ""
                caps = (all(c.isupper() for c in letters) if len(letters) > 1
                        else nxt.isalpha() and nxt.isupper() if nxt.isalpha()
                        else prev.isalpha() and prev.isupper())
                cyr = cyr.upper() if caps else cyr[0].upper() + cyr[1:]
            out.append(cyr)
            i += n
            break
        else:
            out.append(text[i])
            i += 1
    return "".join(out)


def to_cyrillic(text: str) -> str:
    spans = [m.span() for m in PROTECTED.finditer(text)]
    spans.sort()
    out, pos = [], 0
    for a, b in spans:
        if a < pos:
            continue
        out.append(convert(text[pos:a]))
        out.append(text[a:b])
        pos = b
    out.append(convert(text[pos:]))
    return "".join(out)


def main() -> None:
    isv = json.loads((LANG / "isv.json").read_text(encoding="utf-8"))
    cyr = {k: to_cyrillic(v) for k, v in isv.items()}
    text = json.dumps(cyr, ensure_ascii=False, indent=2) + "\n"
    (LANG / "isv-Cyrl.json").write_text(text, encoding="utf-8", newline="\n")
    print(f"{len(cyr)} keys -> isv-Cyrl.json")


if __name__ == "__main__":
    main()
