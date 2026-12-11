#!/usr/bin/env bash
set -euo pipefail

checker="$(dirname "$0")/check-aot-warnings.sh"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
log="$scratch/publish.log"
baseline="$scratch/baseline.txt"

if bash "$checker" "$log" --print > "$scratch/missing.log" 2>&1; then
    echo 'Missing publish log was accepted' >&2
    exit 1
fi
printf 'IL2057: Akka.Cluster.Example: warning detail\r\n' > "$baseline"
printf 'ILC : Trim analysis warning IL2057: Akka.Cluster.Example: warning detail [example.csproj]\n' > "$log"
bash "$checker" "$log" "$baseline"

printf 'ILC : Trim analysis warning IL2057: Akka.Cluster.OtherMember: warning detail [example.csproj]\n' >> "$log"
if bash "$checker" "$log" "$baseline" > "$scratch/other-member.log" 2>&1; then
    echo 'An unrelated dependency warning with the same ID was accepted' >&2
    exit 1
fi
printf 'Generating native code\n' > "$log"
bash "$checker" "$log" "$baseline" > "$scratch/gone.log"

printf 'ILC : Trim analysis warning IL2057: Akka.Reminders.Example: new warning [example.csproj]\n' >> "$log"
if bash "$checker" "$log" "$baseline" > "$scratch/new-warning.log" 2>&1; then
    echo 'New Reminders warning was accepted' >&2
    exit 1
fi
