#!/bin/sh
# Builds once, then runs groups of test classes at the same time. Output only of failures and the totals.
cd "$(dirname "$0")/.." || exit 1
logs=$(mktemp -d); pids=
dotnet build tests/TroutUlator.Tests -v q --nologo > "$logs/build" 2>&1; built=$?
grep -E 'error|warning' "$logs/build" | sort -u | cut -c1-240
if [ $built -ne 0 ]; then rm -r "$logs"; echo "BUILD FAILED, no tests run"; exit 1; fi # not the tests of an older build
run() { dotnet test tests/TroutUlator.Tests --no-build --nologo -l "console;verbosity=normal" --filter "$2" > "$logs/$1" 2>&1 & pids="$pids $!"; }
run core "FullyQualifiedName~CoreTests"
run languages "FullyQualifiedName~LanguageTests"
run app "FullyQualifiedName!~CoreTests&FullyQualifiedName!~LanguageTests"
code=0; for p in $pids; do wait "$p" || code=1; done
for f in core languages app; do echo "== $f"; grep -v -E 'Powodzenie |Passed |^$|xUnit|MethodBaseInvoker|RuntimeMethod|VSTest|Microsoft' "$logs/$f" | cut -c1-900 | tail -60; done
rm -r "$logs"; exit $code
