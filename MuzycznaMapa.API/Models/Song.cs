namespace MuzycznaMapa.API.Models;

public class Song{
    public int Id { get; set; }
    public string TileId { get; set; } = string.Empty; // np. "53_10"
    public string VideoId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CountryCode { get; set; }  // np. "PL"
    public string? RegionCode { get; set; }   // np. "PL-KP"
}