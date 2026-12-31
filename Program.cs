using System.Globalization;
using GeoConvert;
using Geohash;
using MapBundle;

try
{
    var world = Maps.Open().Load("World");
    var countries = new ZoneIndex<Feature>(Polygons(world.Borders));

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

        var country = countries.Find(latitude, longitude).FirstOrDefault();
        if (country is null)
        {
            Console.WriteLine("Country: not found");
            Console.WriteLine("Regions: not found");
            Console.WriteLine("Nearest city within 10 km: not found");
            continue;
        }

        var countryCode = Text(country, "iso1");
        var regions = new ZoneIndex<Feature>(Polygons(world.StatesProvinces.Where(feature =>
            Text(feature, "iso2").StartsWith(countryCode + "-", StringComparison.OrdinalIgnoreCase))));
        var matches = regions.Find(latitude, longitude)
            .Distinct()
            .Select(feature => (Feature: feature, Level: AdminLevel(feature)))
            .OrderByDescending(match => match.Level)
            .ToList();
        var region = matches.FirstOrDefault().Feature;
        var city = world.Cities
            .Where(feature => feature.Geometry is GeoConvert.Point && Text(feature, "name").Length > 0)
            .Select(feature => (Feature: feature, Distance: Distance(latitude, longitude, ((GeoConvert.Point)feature.Geometry!).Coordinate)))
            .Where(candidate => candidate.Distance <= 10)
            .OrderBy(candidate => candidate.Distance)
            .FirstOrDefault(candidate =>
            {
                var point = ((GeoConvert.Point)candidate.Feature.Geometry!).Coordinate;
                return countries.Find(point.Y, point.X).Contains(country) &&
                       (region is null || regions.Find(point.Y, point.X).Contains(region));
            });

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
            ? "Nearest city within 10 km: not found"
            : $"Nearest city within 10 km: {Text(city.Feature, "name")} ({city.Distance:F1} km)");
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
