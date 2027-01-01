# Geolocate

A command-line tool that looks up the country and administrative regions containing a
coordinate using the offline [MapBundle World dataset](https://github.com/Papyrine/MapBundle)
and [geohash-dotnet](https://github.com/Postlagerkarte/geohash-dotnet).

## Run

```sh
dotnet run
```

At each prompt, enter latitude followed by longitude in decimal degrees,
separated by a space or comma (for example, `51.5074 -0.1278` or
`51.5074, -0.1278`). Coordinates must be within latitude `-90..90` and
longitude `-180..180`. Invalid input is rejected and the prompt is repeated.
End input with Ctrl+D (Ctrl+Z then Enter on Windows).

The output includes the containing country and all matching administrative
regions available in the dataset, ordered by OpenStreetMap administrative level
(highest first, with unknown levels last). A higher level generally means a
more local boundary, but level descriptions vary by country; the bundled
regions can also overlap or omit administrative levels.

MapBundle's cities layer contains named city/town points, not city boundary
polygons; the CLI reports the nearest such point within 100 km that also
lies in the same country and the highest-level matching region. Otherwise, it
reports no city. The distance is followed by the compass direction (N, NE, E,
SE, S, SW, W or NW) from the city to the entered coordinate; for example,
`2.4 km SW of city` means the coordinate is south-west of the city. The time
taken by each lookup is shown in total and separately for the country, region,
and city stages. Region and city stages are skipped when no country is found.
Stage timings include any first-use loading and index construction, so initial
lookups can take longer than subsequent lookups. The dataset is offline and is
copied alongside the built app.

## Data attribution and package exemption

The World boundary data is derived from OpenStreetMap and licensed under the
[ODbL](https://opendatacommons.org/licenses/odbl/); retain the attribution
“© OpenStreetMap contributors” and comply with the ODbL. City data is from
Natural Earth (public domain). See the MapBundle documentation for complete
data sources and licensing terms.

The project configures MapBundle's `SmallRevenue` SponsorCheck exemption at
the user's direction. The package publisher describes this exemption as
applying to users with annual gross revenue below US$10,000; users are
responsible for confirming that they qualify.