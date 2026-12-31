#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."
dotnet build --nologo >/dev/null
output=$(printf '%s\n' \
    '53.379415269645555, -1.4706292237031975' \
    '52.19564565949154, 0.23763580630743866' \
    '0, -140' | dotnet run --no-build)

for expected in \
    $'Country: United Kingdom\nRegions (most specific first):\n  Admin level 8: Sheffield\n  Admin level 4: England\n  Admin level 2: United Kingdom\nNearest city within 10 km: Sheffield (2.4 km)' \
    $'Country: United Kingdom\nRegions (most specific first):\n  Admin level 6: Cambridgeshire\n  Admin level 4: England\n  Admin level 2: United Kingdom\nNearest city within 10 km: Cambridge (8.3 km)' \
    $'Country: not found\nRegions: not found\nNearest city within 10 km: not found'
do
    if [[ $output != *"$expected"* ]]; then
        printf 'Expected output not found:\n%s\n\nActual output:\n%s\n' "$expected" "$output" >&2
        exit 1
    fi
done

echo "Lookup checks passed."
