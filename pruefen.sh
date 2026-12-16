#!/bin/sh
set -eu
cd "$(dirname "$0")"

# Die beiden Builds teilen sich Core/obj. Erst die fertigen Prüfungen
# dürfen parallel zum Debug-Build des Spiels laufen.
python3 build.py checks
python3 build.py debug &
game=$!

# Nur diesen kurzen Testlauf sofort optimieren. Ausgabe beider Läufe trennen.
status=0
report=$(DOTNET_TieredCompilation=0 dotnet Checks/bin/Release/net10.0/Checks.dll --mit-spielen) || status=$?
wait "$game" || status=$?
printf '%s\n' "$report"
exit "$status"
