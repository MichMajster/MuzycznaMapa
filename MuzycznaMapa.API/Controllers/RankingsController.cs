using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Data;
using Npgsql;

namespace MuzycznaMapa.API.Controllers;

[ApiController]
[Route("api/rankings")]
public class RankingsController : ControllerBase
{
    private readonly AppDbContext _db;

    public RankingsController(AppDbContext db)
    {
        _db = db;
    }

    public sealed record RankingItemDto(string VideoId, string Title, long Count);
    public sealed record ComparedRankingItemDto(
    string VideoId,
    string Title,
    long CountA,
    long CountB,
    double Score);

    [HttpGet("world")]
    public async Task<ActionResult<List<RankingItemDto>>> GetByWorld(
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var take = Math.Clamp(limit, 1, 100);

        var sql = """
            SELECT
                s."VideoId" AS "VideoId",
                COALESCE(v."Title", s."VideoId") AS "Title",
                s."Count" AS "Count"
            FROM public.world_song_stats s
            LEFT JOIN public.videos v ON v."VideoId" = s."VideoId"
            ORDER BY s."Count" DESC, s."VideoId" ASC
            LIMIT @limit;
            """;

        var items = await _db.Database
            .SqlQueryRaw<RankingItemDto>(
                sql,
                new NpgsqlParameter("@limit", take))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("country/{countryCode}")]
    public async Task<ActionResult<List<RankingItemDto>>> GetByCountry(
        string countryCode,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var code = countryCode.Trim().ToUpperInvariant();
        var take = Math.Clamp(limit, 1, 100);

        var sql = """
            SELECT
                s."VideoId" AS "VideoId",
                COALESCE(v."Title", s."VideoId") AS "Title",
                s."Count" AS "Count"
            FROM public.country_song_stats s
            LEFT JOIN public.videos v ON v."VideoId" = s."VideoId"
            WHERE UPPER(s."CountryCode") = @code
            ORDER BY s."Count" DESC, s."VideoId" ASC
            LIMIT @limit;
            """;

        var items = await _db.Database
            .SqlQueryRaw<RankingItemDto>(
                sql,
                new NpgsqlParameter("@code", code),
                new NpgsqlParameter("@limit", take))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("region/{regionCode}")]
    public async Task<ActionResult<List<RankingItemDto>>> GetByRegion(
        string regionCode,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var code = regionCode.Trim().ToUpperInvariant();
        var take = Math.Clamp(limit, 1, 100);

        var sql = """
            SELECT
                s."VideoId" AS "VideoId",
                COALESCE(v."Title", s."VideoId") AS "Title",
                s."Count" AS "Count"
            FROM public.region_song_stats s
            LEFT JOIN public.videos v ON v."VideoId" = s."VideoId"
            WHERE UPPER(s."RegionCode") = @code
            ORDER BY s."Count" DESC, s."VideoId" ASC
            LIMIT @limit;
            """;

        var items = await _db.Database
            .SqlQueryRaw<RankingItemDto>(
                sql,
                new NpgsqlParameter("@code", code),
                new NpgsqlParameter("@limit", take))
            .ToListAsync(ct);

        return Ok(items);
    }


    [HttpGet("compare/{typeA}/{codeA}/{typeB}/{codeB}")]
    public async Task<ActionResult<List<ComparedRankingItemDto>>> Compare(
        string typeA,
        string codeA,
        string typeB,
        string codeB,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var tA = typeA.Trim().ToLowerInvariant();
        var tB = typeB.Trim().ToLowerInvariant();
        var cA = codeA.Trim().ToUpperInvariant();
        var cB = codeB.Trim().ToUpperInvariant();

        if ((tA != "country" && tA != "region") || (tB != "country" && tB != "region"))
            return BadRequest("Dozwolone typy to 'country' lub 'region'.");

        if (string.IsNullOrWhiteSpace(cA) || string.IsNullOrWhiteSpace(cB))
            return BadRequest("Podaj oba kody.");

        if (tA == tB && cA == cB)
            return BadRequest("Wybierz dwa różne obszary.");

        var take = Math.Clamp(limit, 1, 100);

        // Wybór tabeli i kolumny po stronie C# na podstawie zwalidowanej białej listy
        var (tableA, colA) = tA == "country"
            ? ("public.country_song_stats", "\"CountryCode\"")
            : ("public.region_song_stats", "\"RegionCode\"");

        var (tableB, colB) = tB == "country"
            ? ("public.country_song_stats", "\"CountryCode\"")
            : ("public.region_song_stats", "\"RegionCode\"");

        var sql = $"""
            WITH total_a AS (
                SELECT COALESCE(SUM("Count"), 0)::double precision AS total
                FROM {tableA}
                WHERE UPPER({colA}) = @codeA AND "Count" > 0
            ),
            total_b AS (
                SELECT COALESCE(SUM("Count"), 0)::double precision AS total
                FROM {tableB}
                WHERE UPPER({colB}) = @codeB AND "Count" > 0
            ),
            shared AS (
                SELECT
                    a."VideoId",
                    a."Count" AS count_a,
                    b."Count" AS count_b,
                    (a."Count"::double precision / NULLIF(ta.total, 0)) AS share_a,
                    (b."Count"::double precision / NULLIF(tb.total, 0)) AS share_b
                FROM {tableA} a
                INNER JOIN {tableB} b
                    ON a."VideoId" = b."VideoId"
                CROSS JOIN total_a ta
                CROSS JOIN total_b tb
                WHERE UPPER(a.{colA}) = @codeA
                AND UPPER(b.{colB}) = @codeB
                AND a."Count" > 0
                AND b."Count" > 0
            )
            SELECT
                s."VideoId" AS "VideoId",
                COALESCE(v."Title", s."VideoId") AS "Title",
                s.count_a AS "CountA",
                s.count_b AS "CountB",
                ROUND(((2.0 * s.share_a * s.share_b) / NULLIF(s.share_a + s.share_b, 0) * 100.0)::numeric, 2)::double precision AS "Score"
            FROM shared s
            LEFT JOIN public.videos v ON v."VideoId" = s."VideoId"
            ORDER BY "Score" DESC, (s.count_a + s.count_b) DESC, s."VideoId" ASC
            LIMIT @limit;
            """;

        var items = await _db.Database
            .SqlQueryRaw<ComparedRankingItemDto>(
                sql,
                new NpgsqlParameter("@codeA", cA),
                new NpgsqlParameter("@codeB", cB),
                new NpgsqlParameter("@limit", take))
            .ToListAsync(ct);

        return Ok(items);
    }
}