using System.Diagnostics;
using System.Text.RegularExpressions;
using NetTopologySuite.Features;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;
using NetTopologySuite.Index.Strtree;
using NetTopologySuite.IO;

namespace MuzycznaMapa.API.Services;

public record GeoResult(string? CountryCode, string? RegionCode);

public interface IGeoResolver
{
    /// <summary>Identyfikator wersji pliku z granicami (zapisywany przy każdym kafelku).</summary>
    string Version { get; }

    /// <summary>Zwraca kraj (ISO 3166-1 alpha-2) i region (ISO 3166-2) dla punktu; null, gdy nieznane.</summary>
    GeoResult Resolve(double lat, double lng);
}

/// <summary>
/// Wczytuje granice regionów (Natural Earth, admin-1) z pliku GeoJSON do pamięci
/// i szybko odpowiada, w którym regionie leży punkt (STRtree + PreparedGeometry).
/// Zarejestrowany jako singleton - plik wczytuje się raz.
/// </summary>
public class GeoJsonRegionResolver : IGeoResolver
{
    private const string FileName = "ne_10m_admin_1_states_provinces.geojson";
    private const double NearbyDegrees = 0.02; // ok. 2 km - kafelki tuż przy brzegu / na wodzie przybrzeżnej

    private static readonly Regex Iso3166_2 = new(@"^[A-Z]{2}-[A-Z0-9]{1,3}$", RegexOptions.Compiled);

    private sealed class Region
    {
        public required Geometry Geometry { get; init; }
        public required IPreparedGeometry Prepared { get; init; }
        public string? CountryCode { get; init; }
        public string? RegionCode { get; init; }
    }

    private readonly STRtree<Region> _tree = new();
    private readonly GeometryFactory _factory = new(new PrecisionModel(), 4326);

    public string Version { get; }

    public GeoJsonRegionResolver(IWebHostEnvironment env, ILogger<GeoJsonRegionResolver> log)
    {
        var path = Path.Combine(env.ContentRootPath, "Data", "geo", FileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Brak pliku z granicami: {path}. Pobierz {FileName} z Natural Earth i wrzuć do Data/geo/.", path);
        }

        Version = $"{FileName}@{File.GetLastWriteTimeUtc(path):yyyyMMdd}";

        var sw = Stopwatch.StartNew();
        var json = File.ReadAllText(path);
        var features = new GeoJsonReader().Read<FeatureCollection>(json);

        var count = 0;
        foreach (var feature in features)
        {
            var geometry = feature.Geometry;
            if (geometry == null || geometry.IsEmpty) continue;

            var regionCode = Attr(feature, "iso_3166_2");
            if (regionCode != null && !Iso3166_2.IsMatch(regionCode)) regionCode = null;

            // kraj bierzemy z prefiksu regionu (spójność hierarchii PL-KP -> PL), a gdy go nie ma - z iso_a2
            var countryCode = regionCode?.Split('-')[0] ?? Attr(feature, "iso_a2");
            if (countryCode is { Length: not 2 }) countryCode = null;

            _tree.Insert(geometry.EnvelopeInternal, new Region
            {
                Geometry = geometry,
                Prepared = PreparedGeometryFactory.Prepare(geometry),
                CountryCode = countryCode,
                RegionCode = regionCode,
            });
            count++;
        }

        _tree.Build(); // po zbudowaniu można tylko czytać (bezpieczne dla wielu wątków)
        log.LogInformation("Wczytano {Count} regionów z {File} w {Ms} ms", count, FileName, sw.ElapsedMilliseconds);
    }

    public GeoResult Resolve(double lat, double lng)
    {
        var point = _factory.CreatePoint(new Coordinate(lng, lat)); // GeoJSON: x = lng, y = lat

        // 1. dokładne trafienie: STRtree odrzuca regiony po prostokątach, reszta sprawdzana dokładnie
        foreach (var region in _tree.Query(point.EnvelopeInternal))
        {
            if (region.Prepared.Intersects(point))
            {
                return new GeoResult(region.CountryCode, region.RegionCode);
            }
        }

        // 2. brak trafienia (np. plaża, woda przybrzeżna) - najbliższy region w pobliżu
        var wide = new Envelope(point.EnvelopeInternal);
        wide.ExpandBy(NearbyDegrees);

        Region? best = null;
        var bestDistance = NearbyDegrees;
        foreach (var region in _tree.Query(wide))
        {
            var d = region.Geometry.Distance(point);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = region;
            }
        }

        return best == null
            ? new GeoResult(null, null)
            : new GeoResult(best.CountryCode, best.RegionCode);
    }

    private static string? Attr(IFeature feature, string name)
    {
        var attributes = feature.Attributes;
        if (attributes == null || !attributes.Exists(name)) return null;

        var value = attributes[name]?.ToString()?.Trim();
        return string.IsNullOrEmpty(value) || value == "-99" ? null : value;
    }
}
