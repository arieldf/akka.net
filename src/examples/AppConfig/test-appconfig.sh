#!/usr/bin/env bash
# Verify that the built sample reads a changed App.config connection string.
set -euo pipefail
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT
cp -R "$1/." "$scratch"
config="$scratch/AppConfig.dll.config"
sed 's/appconfig.db/another-journal.db/' "$config" > "$scratch/override.config"
mv "$scratch/override.config" "$config"
dotnet "$scratch/AppConfig.dll" | grep -Fx 'SQLite journal database: another-journal.db'
