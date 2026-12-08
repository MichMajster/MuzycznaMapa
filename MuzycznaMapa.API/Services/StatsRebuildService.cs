using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Data;

namespace MuzycznaMapa.API.Services;

/// <summary>
/// Awaryjne (i jednorazowe po wdrożeniu) przeliczenie wszystkiego od zera z tabeli Songs:
/// kraj/region na piosenkach, wiersze w videos i wszystkie tabele rankingów.
/// Uruchamiane ręcznie: dotnet run -- --rebuild-stats  (gdy aplikacja nie przyjmuje zapisów).
/// </summary>
public class StatsRebuildService
{
    private readonly AppDbContext _db;
    private readonly TileRegionService _tileRegions;
    private readonly ILogger<StatsRebuildService> _log;

    public StatsRebuildService(AppDbContext db, TileRegionService tileRegions, ILogger<StatsRebuildService> log)
    {
        _db = db;
        _tileRegions = tileRegions;
        _log = log;
    }

    public async Task RebuildAsync(CancellationToken ct = default)
    {
        // 1. kraj i region dla każdego kafelka, na którym są piosenki (leniwie, z zapisem do tile_regions)
        var tiles = await _db.Songs.AsNoTracking().Select(s => s.TileId).Distinct().ToListAsync(ct);
        _log.LogInformation("Przeliczam region dla {Count} kafelków", tiles.Count);
        foreach (var tile in tiles)
        {
            await _tileRegions.GetOrResolveAsync(tile, ct);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // 2. kraj i region wpisane na piosenki
        await _db.Database.ExecuteSqlRawAsync(@"
            UPDATE ""Songs"" s
            SET ""CountryCode"" = t.""CountryCode"", ""RegionCode"" = t.""RegionCode""
            FROM tile_regions t
            WHERE s.""TileId"" = t.""TileId""", ct);

        // 3. brakujące filmy (tytuł z najnowszej piosenki; TitleCheckedAt = epoka, więc odświeży się z YouTube)
        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO videos (""VideoId"", ""Title"", ""IsAvailable"", ""TitleCheckedAt"")
            SELECT DISTINCT ON (""VideoId"") ""VideoId"", LEFT(""Title"", 300), TRUE, to_timestamp(0)
            FROM ""Songs""
            ORDER BY ""VideoId"", ""CreatedAt"" DESC
            ON CONFLICT (""VideoId"") DO NOTHING", ct);

        // 4. rankingi od zera
        await _db.Database.ExecuteSqlRawAsync(@"DELETE FROM world_song_stats", ct);
        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO world_song_stats (""VideoId"", ""Count"", ""UpdatedAt"")
            SELECT ""VideoId"", COUNT(*), now() FROM ""Songs"" GROUP BY ""VideoId""", ct);

        await _db.Database.ExecuteSqlRawAsync(@"DELETE FROM country_song_stats", ct);
        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO country_song_stats (""CountryCode"", ""VideoId"", ""Count"", ""UpdatedAt"")
            SELECT ""CountryCode"", ""VideoId"", COUNT(*), now() FROM ""Songs""
            WHERE ""CountryCode"" IS NOT NULL
            GROUP BY ""CountryCode"", ""VideoId""", ct);

        await _db.Database.ExecuteSqlRawAsync(@"DELETE FROM region_song_stats", ct);
        await _db.Database.ExecuteSqlRawAsync(@"
            INSERT INTO region_song_stats (""RegionCode"", ""CountryCode"", ""VideoId"", ""Count"", ""UpdatedAt"")
            SELECT ""RegionCode"", MAX(""CountryCode""), ""VideoId"", COUNT(*), now() FROM ""Songs""
            WHERE ""RegionCode"" IS NOT NULL
            GROUP BY ""RegionCode"", ""VideoId""", ct);

        await tx.CommitAsync(ct);
        _log.LogInformation("Rankingi przeliczone");
    }
}