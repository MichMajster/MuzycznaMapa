using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Models;

namespace MuzycznaMapa.API.Models
{
    // Jedno miejsce na metadane filmu. Tytuł jest tylko tutaj (nie w statystykach),
    // więc jego zmiana na YouTube wymaga aktualizacji jednego wiersza.
    public class Video
    {
        public string VideoId { get; set; } = "";
        public string? Title { get; set; }
        public bool IsAvailable { get; set; } = true;   // false, gdy YouTube zwraca 404 (usunięty/prywatny)
        public DateTime TitleCheckedAt { get; set; }    // kiedy ostatnio pobrano tytuł z YouTube
    }

    // Ranking światowy: jeden wiersz na utwór.
    public class WorldSongStat
    {
        public string VideoId { get; set; } = "";
        public long Count { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // Ranking kraju (ISO 3166-1 alpha-2, np. "PL"): jeden wiersz na parę (kraj, utwór).
    public class CountrySongStat
    {
        public string CountryCode { get; set; } = "";
        public string VideoId { get; set; } = "";
        public long Count { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // Ranking regionu (ISO 3166-2, np. "PL-KP", "DE-BY", "US-CA"): jeden wiersz na parę (region, utwór).
    public class RegionSongStat
    {
        public string RegionCode { get; set; } = "";
        public string CountryCode { get; set; } = ""; // dla wygody zapytań i spójności hierarchii
        public string VideoId { get; set; } = "";
        public long Count { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}