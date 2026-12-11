#!/usr/bin/env bash
# Run against a built benchmark assembly.
set -euo pipefail
assembly="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
scratch="$(mktemp -d)"
trap 'rm -rf "$scratch"' EXIT

for culture in de_DE.UTF-8 en_US.UTF-8; do
    mkdir "$scratch/$culture"
    (
        cd "$scratch/$culture"
        LANG="$culture" LC_ALL="$culture" dotnet "$assembly" --cluster-size=0 --sample-duration=1 --samples=1 --delay=0 --warm-up-count=0
        awk -F, '
            NR == 6 {
                if (NF != 7) exit 1
                for (i = 1; i <= NF; i++)
                    if ($i !~ /^[0-9]+(\.[0-9]+)?([Ee][+-]?[0-9]+)?$/) exit 1
            }
            END { if (NR != 6) exit 1 }
        ' CpuBenchmark_*.csv
    )
done
