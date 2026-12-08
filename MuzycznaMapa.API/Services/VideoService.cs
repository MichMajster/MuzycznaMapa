using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Data;
using MuzycznaMapa.API.Models;

namespace MuzycznaMapa.API.Services;

public record VideoInfo(string? Title, bool IsAvailable);

/// <summary>
/// Dba o to, żeby każdy film z piosenek miał wiersz w tabeli videos (tytuł pobieramy z YouTube po stronie serwera,
/// a nie od klienta). Sprawdza też, czy film da się odtworzyć w osadzonym playerze.
/// </summary>
public class VideoService
{
    private static readonly Regex VideoIdRegex = new("^[A-Za-z0-9_-]{11}$", RegexOptions.Compiled);

    private readonly AppDbContext _db;
    private readonly HttpClient _http;
    private readonly ILogger<VideoService> _log;

    public VideoService(AppDbContext db, HttpClient http, ILogger<VideoService> log)
    {
        _db = db;
        _http = http;
        _log = log;
    }

    public static bool IsValidVideoId(string? id) => id != null && VideoIdRegex.IsMatch(id);

    /// <summary>Zwraca informacje o filmie; przy pierwszym użyciu pobiera tytuł z YouTube i zapisuje go.</summary>
    public async Task<VideoInfo> EnsureAsync(string videoId, CancellationToken ct = default)
    {
        var existing = await _db.Videos.AsNoTracking().FirstOrDefaultAsync(v => v.VideoId == videoId, ct);
        if (existing != null)
        {
            return new VideoInfo(existing.Title, existing.IsAvailable);
        }

        // zapytanie sieciowe poza transakcją bazy - nie trzymamy blokad, gdy YouTube odpowiada wolno
        var fetched = await FetchAsync(videoId, ct);

        // ON CONFLICT DO NOTHING: gdy dwie osoby jednocześnie dodadzą nowy film, wygra pierwszy zapis
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO videos (""VideoId"", ""Title"", ""IsAvailable"", ""TitleCheckedAt"")
            VALUES ({videoId}, {fetched.Title}, {fetched.IsAvailable}, {DateTime.UtcNow})
            ON CONFLICT (""VideoId"") DO NOTHING", ct);

        return fetched;
    }

    private async Task<VideoInfo> FetchAsync(string videoId, CancellationToken ct)
    {
        var url = $"https://www.youtube.com/oembed?url=https://www.youtube.com/watch?v={videoId}&format=json";

        try
        {
            using var response = await _http.GetAsync(url, ct);

            // 404 = film nie istnieje albo jest prywatny, 401 = właściciel zablokował osadzanie
            // (w obu przypadkach nasz player go nie odtworzy)
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized)
            {
                return new VideoInfo(null, false);
            }

            if (!response.IsSuccessStatusCode)
            {
                _log.LogWarning("oEmbed dla {VideoId} zwrócił {Status}", videoId, (int)response.StatusCode);
                return new VideoInfo(null, true); // nie wiemy - nie blokujemy użytkownika
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

            var title = doc.RootElement.TryGetProperty("title", out var t) ? t.GetString() : null;
            if (title is { Length: > 300 }) title = title[..300];

            return new VideoInfo(title, true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _log.LogWarning(ex, "Nie udało się pobrać tytułu dla {VideoId}", videoId);
            return new VideoInfo(null, true); // awaria sieci nie powinna blokować dodawania
        }
    }
}