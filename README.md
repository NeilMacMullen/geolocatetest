# Geolocate

A command-line tool that looks up the country and state/province containing a
coordinate using the offline [MapBundle World dataset](https://github.com/Papyrine/MapBundle)
and [geohash-dotnet](https://github.com/Postlagerkarte/geohash-dotnet).

## Run

```sh
dotnet run -- 51.5074 -0.1278
```

Pass latitude followed by longitude, in decimal degrees. Coordinates must be
within latitude `-90..90` and longitude `-180..180`.

The output includes the containing country and, when available, the
state/province. MapBundle's cities layer contains named city/town points, not
city boundary polygons; the CLI reports the nearest such point within 10 km
that also lies in the same country and region. Otherwise, it reports no nearby
city. The dataset is offline and is copied alongside the built app.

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