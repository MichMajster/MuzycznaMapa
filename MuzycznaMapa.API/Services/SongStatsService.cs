using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Data;

namespace MuzycznaMapa.API.Services;

/// <summary>
/// Atomowe aktualizacje liczników rankingów (świat, kraj, region).
/// Wywołuj WEWNĄTRZ transakcji razem ze zmianą w tabeli Songs.
///
/// Dlaczego nie gubi inkrementów: każda zmiana to pojedyncze zdanie SQL wykonywane przez bazę
/// (INSERT ... ON CONFLICT DO UPDATE SET Count = Count + n), więc nie ma odczytu i zapisu po stronie C#.
/// Dlaczego nie powoduje zakleszczeń: zawsze blokujemy wiersze w tej samej kolejności:
/// świat -> kraj -> region.
/// </summary>
public class SongStatsService
{
    private readonly AppDbContext _db;

    public SongStatsService(AppDbContext db)
    {
        _db = db;
    }

    /// <param name="delta">dodatnia = dodano piosenki, ujemna = usunięto piosenki</param>
    public async Task ApplyAsync(
        string videoId, string? countryCode, string? regionCode, int delta, CancellationToken ct = default)
    {
        if (delta == 0) return;

        var now = DateTime.UtcNow;

        // region zawsze ma kraj (hierarchia: PL-KP -> PL)
        if (regionCode != null && countryCode == null) countryCode = regionCode.Split('-')[0];

        if (delta > 0)
        {
            // 1. świat
            await _db.Database.ExecuteSqlInterpolatedAsync($@"
                INSERT INTO world_song_stats (""VideoId"", ""Count"", ""UpdatedAt"")
                VALUES ({videoId}, {(long)delta}, {now})
                ON CONFLICT (""VideoId"") DO UPDATE
                SET ""Count"" = world_song_stats.""Count"" + EXCLUDED.""Count"",
                    ""UpdatedAt"" = EXCLUDED.""UpdatedAt""", ct);

            // 2. kraj
            if (countryCode != null)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO country_song_stats (""CountryCode"", ""VideoId"", ""Count"", ""UpdatedAt"")
                    VALUES ({countryCode}, {videoId}, {(long)delta}, {now})
                    ON CONFLICT (""CountryCode"", ""VideoId"") DO UPDATE
                    SET ""Count"" = country_song_stats.""Count"" + EXCLUDED.""Count"",
                        ""UpdatedAt"" = EXCLUDED.""UpdatedAt""", ct);
            }

            // 3. region
            if (regionCode != null)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO region_song_stats (""RegionCode"", ""CountryCode"", ""VideoId"", ""Count"", ""UpdatedAt"")
                    VALUES ({regionCode}, {countryCode}, {videoId}, {(long)delta}, {now})
                    ON CONFLICT (""RegionCode"", ""VideoId"") DO UPDATE
                    SET ""Count"" = region_song_stats.""Count"" + EXCLUDED.""Count"",
                        ""UpdatedAt"" = EXCLUDED.""UpdatedAt""", ct);
            }
        }
        else
        {
            var n = (long)-delta;

            // GREATEST(..., 0): licznik nigdy nie spadnie poniżej zera.
            // Wiersze z zerem zostają w tabeli (ranking pomija Count = 0), usunie je późniejsze sprzątanie.
            await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE world_song_stats
                SET ""Count"" = GREATEST(""Count"" - {n}, 0), ""UpdatedAt"" = {now}
                WHERE ""VideoId"" = {videoId}", ct);

            if (countryCode != null)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE country_song_stats
                    SET ""Count"" = GREATEST(""Count"" - {n}, 0), ""UpdatedAt"" = {now}
                    WHERE ""CountryCode"" = {countryCode} AND ""VideoId"" = {videoId}", ct);
            }

            if (regionCode != null)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE region_song_stats
                    SET ""Count"" = GREATEST(""Count"" - {n}, 0), ""UpdatedAt"" = {now}
                    WHERE ""RegionCode"" = {regionCode} AND ""VideoId"" = {videoId}", ct);
            }
        }
    }
}