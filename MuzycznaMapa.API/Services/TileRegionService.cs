using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Data;
using MuzycznaMapa.API.Models;

namespace MuzycznaMapa.API.Services;

/// <summary>
/// Zwraca kraj i region dla kafelka. Pierwszy raz liczy z granic i zapisuje w tile_regions,
/// kolejne razy bierze gotowy wynik z bazy.
/// </summary>
public class TileRegionService
{
    private const int GridZ = 16; // musi się zgadzać z GRID_Z we froncie (GridLayer.jsx)
    private const int N = 1 << GridZ;

    private readonly AppDbContext _db;
    private readonly IGeoResolver _geo;

    public TileRegionService(AppDbContext db, IGeoResolver geo)
    {
        _db = db;
        _geo = geo;
    }

    public async Task<GeoResult> GetOrResolveAsync(string tileId, CancellationToken ct = default)
    {
        var existing = await _db.Set<TileRegion>()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TileId == tileId, ct);

        if (existing != null)
        {
            return new GeoResult(existing.CountryCode, existing.RegionCode);
        }

        // nieprawidłowy lub stary format kafelka (np. "53_10") - nic nie zapisujemy
        if (!TryGetTileCenter(tileId, out var lat, out var lng))
        {
            return new GeoResult(null, null);
        }

        var result = _geo.Resolve(lat, lng);

        // ON CONFLICT DO NOTHING: gdy dwie osoby jednocześnie zapiszą pierwszą piosenkę na kafelku,
        // wynik jest ten sam (deterministyczny), więc nie ma znaczenia, kto wstawi pierwszy
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO tile_regions (""TileId"", ""CountryCode"", ""RegionCode"", ""GeoVersion"", ""ResolvedAt"")
            VALUES ({tileId}, {result.CountryCode}, {result.RegionCode}, {_geo.Version}, {DateTime.UtcNow})
            ON CONFLICT (""TileId"") DO NOTHING", ct);

        return result;
    }

    /// <summary>Czy to poprawny identyfikator kafelka w formacie "16_x_y" (w zakresie siatki)?</summary>
    public static bool IsValidTileId(string tileId) => TryGetTileCenter(tileId, out _, out _);

    // "16_x_y" -> środek kafelka (ten sam wzór co w GridLayer.jsx)
    private static bool TryGetTileCenter(string tileId, out double lat, out double lng)
    {
        lat = lng = 0;

        var parts = tileId.Split('_');
        if (parts.Length != 3
            || !int.TryParse(parts[0], out var z) || z != GridZ
            || !int.TryParse(parts[1], out var x)
            || !int.TryParse(parts[2], out var y)
            || x < 0 || y < 0 || x >= N || y >= N)
        {
            return false;
        }

        lng = (x + 0.5) / N * 360.0 - 180.0;
        var n = Math.PI - 2.0 * Math.PI * (y + 0.5) / N;
        lat = 180.0 / Math.PI * Math.Atan(Math.Sinh(n));
        return true;
    }
}