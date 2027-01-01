#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."
dotnet build --nologo >/dev/null
output=$(printf '%s\n' \
    '53.379415269645555, -1.4706292237031975' \
    '52.19564565949154, 0.23763580630743866' \
    '0, -140' \
    '57.5, -4.9' \
    '72, -40' | dotnet run --no-build)

for expected in \
    $'Country: United Kingdom\nRegions (most specific first):\n  Admin level 8: Sheffield\n  Admin level 4: England\n  Admin level 2: United Kingdom\nNearest city: Sheffield (2.4 km NE of city)\nLookup time: ' \
    $'Country: United Kingdom\nRegions (most specific first):\n  Admin level 6: Cambridgeshire\n  Admin level 4: England\n  Admin level 2: United Kingdom\nNearest city: Cambridge (8.3 km E of city)' \
    $'Country: not found\nRegions: not found\nNearest city: not found' \
    $'Nearest city: Inverness (40.0 km W of city)' \
    $'Admin level 7: Sermersooq\nNearest city: not found'
do
    if [[ $output != *"$expected"* ]]; then
        printf 'Expected output not found:\n%s\n\nActual output:\n%s\n' "$expected" "$output" >&2
        exit 1
    fi
done

for stage in 'Country' 'Region' 'City'; do
    expected_count=4
    [[ $stage == 'Country' ]] && expected_count=5
    count=$(grep -Ec "^  $stage lookup: [0-9]+\\.[0-9] ms$" <<<"$output" || true)
    if [[ $count -ne $expected_count ]]; then
        printf 'Expected %s timed %s lookups, got %s\n%s\n' "$expected_count" "$stage" "$count" "$output" >&2
        exit 1
    fi
done

if [[ $output != *$'  Region lookup: skipped\n  City lookup: skipped'* ]]; then
    printf 'Expected skipped region and city timings when no country is found:\n%s\n' "$output" >&2
    exit 1
fi

echo "Lookup checks passed."
