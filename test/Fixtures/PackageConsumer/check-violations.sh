#!/usr/bin/env bash
# Builds Violations, which must fail with exactly the rules that its line comments name.
set -euo pipefail
cd "$(dirname "$0")"

if log=$(DOTNET_CLI_UI_LANGUAGE=en-US dotnet build Violations "$@" 2>&1); then
    echo "Violations built without errors."
    exit 1
fi

# Both lists hold one "line rule" entry per reported line. The build log repeats its errors in the summary.
expected=$(grep -nE '// HLib[0-9]+$' Violations/Violations.cs | sed -E 's/^([0-9]+):.*(HLib[0-9]+)$/\1 \2/' | sort -u)
actual=$(sed -nE 's/.*Violations\.cs\(([0-9]+),[0-9]+\): error ([A-Za-z]+[0-9]+):.*/\1 \2/p' <<< "$log" | sort -u)

if ! diff <(echo "$expected") <(echo "$actual"); then
    echo "$log"
    exit 1
fi

echo "$actual"
