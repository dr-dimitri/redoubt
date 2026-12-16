#!/bin/sh
set -eu
cd "$(dirname "$0")"
python3 .github/build.py checks

# Die beiden Builds teilen sich Core/obj. Erst die fertigen Prüfungen
# dürfen parallel zum Debug-Build des Spiels laufen.
dotnet build -c Release Checks
python3 .github/build.py debug &
game=$!

# Nur diesen kurzen Testlauf sofort optimieren. Ausgabe beider Läufe trennen.
status=0
report=$(DOTNET_TieredCompilation=0 dotnet Checks/bin/Release/net10.0/Checks.dll --mit-spielen) || status=$?
wait "$game" || status=$?
printf '%s\n' "$report"
exit "$status"
