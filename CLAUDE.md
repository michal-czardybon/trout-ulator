# Trout-ulator — notes for Claude Code

Requirements: `trout-ulator.md`. Decisions with reasons: `docs/DESIGN.md`; keep it up to date.

## Rules
- Code, comments and docs are in English.
- Do not commit or push unless asked.
- No external mathematical libraries: `TroutUlator.Core` has no package references.
- All UI text goes through `Loc`: a new key goes to every `src/TroutUlator.App/Lang/*.json` (skills isv-translator, neolatino-translator,
  folkspraak-translator); `isv-Cyrl.json` is made by `py tools/make_isv_cyrl.py`. Accepted unknown words: `tools/*-allow.txt`.
- Look and feel: that of Eel-ditor and Pho-tuna (neighbouring folders); the colours in `Views/Styles.axaml` are theirs.
- Every bug fix gets a regression test.

## Build and test
- `sh tools/run-tests.sh` builds once and runs the groups at the same time (about 10 s). `TROUTULATOR_SHOTS=<folder>` saves pictures of the windows.
- The user may have the app running from `bin/daily` (`build-and-run.bat`). Never kill it.
- `TROUTULATOR_CONFIG_DIR` keeps settings and history apart from the user's.
- `tools/make_icon.py` needs Pillow.
