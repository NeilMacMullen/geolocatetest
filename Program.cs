using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using GeoConvert;
using Geohash;
using MapBundle;

const double MaxCityDistanceKm = 100;
const double EarthRadiusKm = 6371.0088;

try
{
    var world = Maps.Open().Load("World");
    var countries = new ZoneIndex<Feature>(Polygons(world.Borders));
    var geography = GeoConverter.Read(Path.Combine(AppContext.BaseDirectory, "data", "geography.geojson")).ToList();
    var continents = new ZoneIndex<Feature>(Polygons(geography.Where(feature => Text(feature, "kind") == "continent")));
    var waters = new ZoneIndex<Feature>(Polygons(geography.Where(feature => Text(feature, "kind") == "water")));
    var islandContinents = new Lazy<ZoneIndex<Feature>>(() =>
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data", "continental-countries.geojson.gz"));
        using var decompressed = new GZipStream(file, CompressionMode.Decompress);
        return new ZoneIndex<Feature>(Polygons(GeoConverter.Read(decompressed, GeoFormat.GeoJson)));
    });
    // MapBundle re-reads a layer on every property access, so load each one only once.
    var cities = world.Cities
        .Where(feature => feature.Geometry is GeoConvert.Point && Text(feature, "name").Length > 0)
        .ToList();
    var statesProvinces = new Lazy<List<Feature>>(() => world.StatesProvinces.ToList());
    // Built on first use for each country, then reused.
    var regionCache = new Dictionary<string, ZoneIndex<Feature>>(StringComparer.OrdinalIgnoreCase);
    var cityCache = new Dictionary<Feature, ZoneIndex<Feature>>();

    while (true)
    {
        Console.Write("Latitude, longitude: ");
        var line = Console.ReadLine();
        if (line is null)
            break;

        var coordinates = line.Contains(',')
            ? line.Split(',', StringSplitOptions.TrimEntries)
            : line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (coordinates.Length != 2 ||
            !double.TryParse(coordinates[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
            !double.TryParse(coordinates[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
            !double.IsFinite(latitude) || !double.IsFinite(longitude) ||
            latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            Console.Error.WriteLine("Enter latitude and longitude in decimal degrees, separated by a space or comma (latitude -90..90, longitude -180..180).");
            continue;
        }

        var stopwatch = Stopwatch.StartNew();
        var continent = continents.Find(latitude, longitude).FirstOrDefault()
            ?? islandContinents.Value.Find(latitude, longitude).FirstOrDefault();
        var water = continent is null ? waters.Find(latitude, longitude).FirstOrDefault() : null;
        var geographyElapsed = stopwatch.Elapsed;
        var country = countries.Find(latitude, longitude).FirstOrDefault();
        var countryEnd = stopwatch.Elapsed;
        var geographyResult = continent is not null
            ? $"Continent: {Text(continent, "name")}"
            : water is not null ? $"Water: {Text(water, "name")}" : "Continent or water: not found";
        if (country is null)
        {
            stopwatch.Stop();
            Console.WriteLine(geographyResult);
            Console.WriteLine("Country: not found");
            Console.WriteLine("Regions: not found");
            Console.WriteLine("Nearest city: not found");
            PrintElapsed(stopwatch.Elapsed, geographyElapsed, countryEnd - geographyElapsed, null, null);
            continue;
        }

        var countryCode = Text(country, "iso1");
        if (!regionCache.TryGetValue(countryCode, out var regions))
        {
            regions = new ZoneIndex<Feature>(Polygons(statesProvinces.Value.Where(feature =>
                Text(feature, "iso2").StartsWith(countryCode + "-", StringComparison.OrdinalIgnoreCase))));
            regionCache.Add(countryCode, regions);
        }
        var matches = regions.Find(latitude, longitude)
            .Distinct()
            .Select(feature => (Feature: feature, Level: AdminLevel(feature)))
            .OrderByDescending(match => match.Level)
            .ToList();
        var region = matches.FirstOrDefault().Feature;
        var regionEnd = stopwatch.Elapsed;
        if (!cityCache.TryGetValue(country, out var nearbyCities))
        {
            nearbyCities = new ZoneIndex<Feature>(cities
                .Select(feature => (Feature: feature, Point: ((GeoConvert.Point)feature.Geometry!).Coordinate))
                .Where(entry => countries.Find(entry.Point.Y, entry.Point.X).Contains(country))
                .Select(entry => (entry.Feature, Circle(entry.Point, MaxCityDistanceKm))));
            cityCache.Add(country, nearbyCities);
        }
        var city = nearbyCities.Find(latitude, longitude)
            .Select(feature => (Feature: feature, Distance: Distance(latitude, longitude, ((GeoConvert.Point)feature.Geometry!).Coordinate)))
            .Where(candidate => candidate.Distance <= MaxCityDistanceKm)
            .OrderBy(candidate => candidate.Distance)
            .FirstOrDefault(candidate =>
            {
                var point = ((GeoConvert.Point)candidate.Feature.Geometry!).Coordinate;
                return region is null || regions.Find(point.Y, point.X).Contains(region);
            });
        var direction = city.Feature is null
            ? ""
            : CompassDirection(((GeoConvert.Point)city.Feature.Geometry!).Coordinate, latitude, longitude);
        stopwatch.Stop();

        Console.WriteLine(geographyResult);
        Console.WriteLine($"Country: {Text(country, "name")}");
        if (matches.Count == 0)
            Console.WriteLine("Regions: not found");
        else
        {
            Console.WriteLine("Regions (most specific first):");
            foreach (var match in matches)
                Console.WriteLine($"  Admin level {match.Level?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}: {Text(match.Feature, "name")}");
        }
        Console.WriteLine(city.Feature is null
            ? "Nearest city: not found"
            : $"Nearest city: {Text(city.Feature, "name")} ({city.Distance:F1} km {direction} of city)");
        PrintElapsed(stopwatch.Elapsed, geographyElapsed, countryEnd - geographyElapsed, regionEnd - countryEnd, stopwatch.Elapsed - regionEnd);
    }

    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MapBundleException or GeoConvertException or ArgumentException)
{
    Console.Error.WriteLine($"Could not load or search map data: {ex.Message}");
    return 1;
}

static string Text(Feature feature, string key) =>
    feature.Properties.TryGetValue(key, out var value) ? value?.ToString() ?? "" : "";

static void PrintElapsed(TimeSpan total, TimeSpan geography, TimeSpan country, TimeSpan? regions, TimeSpan? city)
{
    static string Format(TimeSpan elapsed) =>
        $"{elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture)} ms";

    Console.WriteLine($"Lookup time: {Format(total)}");
    Console.WriteLine($"  Geography lookup: {Format(geography)}");
    Console.WriteLine($"  Country lookup: {Format(country)}");
    Console.WriteLine($"  Region lookup: {(regions is { } regionTime ? Format(regionTime) : "skipped")}");
    Console.WriteLine($"  City lookup: {(city is { } cityTime ? Format(cityTime) : "skipped")}");
}

// Initial great-circle bearing from the city to the location, as one of 8 compass points.
static string CompassDirection(Position from, double latitude, double longitude)
{
    const double radians = Math.PI / 180;
    var lat1 = from.Y * radians;
    var lat2 = latitude * radians;
    var dLon = (longitude - from.X) * radians;
    var bearing = Math.Atan2(
        Math.Sin(dLon) * Math.Cos(lat2),
        Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon)) / radians;
    string[] points = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];
    return points[(int)Math.Round((bearing + 360) % 360 / 45) % 8];
}

static int? AdminLevel(Feature feature) =>
    int.TryParse(Text(feature, "admin_level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var level)
        ? level
        : null;

static IEnumerable<(Feature, GeoPolygon)> Polygons(IEnumerable<Feature> features)
{
    foreach (var feature in features)
    {
        var polygons = feature.Geometry switch
        {
            Polygon polygon => new[] { polygon },
            MultiPolygon multi => multi.Polygons,
            _ => Array.Empty<Polygon>()
        };
        foreach (var polygon in polygons)
        {
            if (polygon.Rings.Count == 0)
                continue;
            var rings = polygon.Rings.Select(ring => ring.Select(point => new GeoPoint(point.Y, point.X)));
            yield return (feature, new GeoPolygon(rings.First(), rings.Skip(1)));
        }
    }
}

static double Distance(double latitude, double longitude, Position point)
{
    const double radians = Math.PI / 180;
    var lat1 = latitude * radians;
    var lat2 = point.Y * radians;
    var dLat = (point.Y - latitude) * radians;
    var dLon = (point.X - longitude) * radians;
    var a = Math.Pow(Math.Sin(dLat / 2), 2) +
            Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(dLon / 2), 2);
    return EarthRadiusKm * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
}

// Slightly larger than the true circle so the polygon's straight edges never cut inside it;
// callers must still check the exact distance.
static GeoPolygon Circle(Position centre, double radiusKm)
{
    const int vertices = 36;
    const double radians = Math.PI / 180;
    // Exactly at a pole every vertex would get the same longitude.
    var lat = Math.Clamp(centre.Y, -89.999, 89.999) * radians;
    var angle = radiusKm * 1.02 / EarthRadiusKm;
    return new GeoPolygon(Enumerable.Range(0, vertices).Select(i =>
    {
        var bearing = i * 2 * Math.PI / vertices;
        var lat2 = Math.Asin(Math.Sin(lat) * Math.Cos(angle) + Math.Cos(lat) * Math.Sin(angle) * Math.Cos(bearing));
        var dLon = Math.Atan2(
            Math.Sin(bearing) * Math.Sin(angle) * Math.Cos(lat),
            Math.Cos(angle) - Math.Sin(lat) * Math.Sin(lat2));
        var longitude = (centre.X + dLon / radians + 540) % 360 - 180;
        return new GeoPoint(lat2 / radians, longitude);
    }));
}
