using System.Diagnostics;
using System.Globalization;
using GeoConvert;
using Geohash;
using MapBundle;

try
{
    var world = Maps.Open().Load("World");
    var countries = new ZoneIndex<Feature>(Polygons(world.Borders));
    // MapBundle re-reads a layer on every property access, so load each one only once.
    var cities = world.Cities
        .Where(feature => feature.Geometry is GeoConvert.Point && Text(feature, "name").Length > 0)
        .ToList();
    var statesProvinces = new Lazy<List<Feature>>(() => world.StatesProvinces.ToList());
    // Built on first use for each country, then reused.
    var regionCache = new Dictionary<string, ZoneIndex<Feature>>(StringComparer.OrdinalIgnoreCase);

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
        var country = countries.Find(latitude, longitude).FirstOrDefault();
        if (country is null)
        {
            stopwatch.Stop();
            Console.WriteLine("Country: not found");
            Console.WriteLine("Regions: not found");
            Console.WriteLine("Nearest city: not found");
            PrintElapsed(stopwatch);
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
        var city = cities
            .Select(feature => (Feature: feature, Distance: Distance(latitude, longitude, ((GeoConvert.Point)feature.Geometry!).Coordinate)))
            .OrderBy(candidate => candidate.Distance)
            .FirstOrDefault(candidate =>
            {
                var point = ((GeoConvert.Point)candidate.Feature.Geometry!).Coordinate;
                return countries.Find(point.Y, point.X).Contains(country) &&
                       (region is null || regions.Find(point.Y, point.X).Contains(region));
            });
        var direction = city.Feature is null
            ? ""
            : CompassDirection(((GeoConvert.Point)city.Feature.Geometry!).Coordinate, latitude, longitude);
        stopwatch.Stop();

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
        PrintElapsed(stopwatch);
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

static void PrintElapsed(Stopwatch stopwatch) =>
    Console.WriteLine($"Lookup time: {stopwatch.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture)} ms");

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
    return 6371.0088 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
}
