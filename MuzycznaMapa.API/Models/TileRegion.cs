using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Models;

namespace MuzycznaMapa.API.Models
{
    // Zapisane mapowanie: kafelek -> kraj i region. Liczone leniwie, przy pierwszej piosence na kafelku.
    public class TileRegion
    {
        public string TileId { get; set; } = "";       // np. "16_36000_21000"
        public string? CountryCode { get; set; }        // np. "PL" (null = poza granicami)
        public string? RegionCode { get; set; }         // np. "PL-KP"
        public string GeoVersion { get; set; } = "";    // wersja pliku z granicami, z którego policzono wiersz
        public DateTime ResolvedAt { get; set; }
    }
}

namespace MuzycznaMapa.API.Data
{
    public static class TileRegionModelConfig
    {
        // Wywołaj w AppDbContext.OnModelCreating: modelBuilder.ConfigureTileRegions();
        public static void ConfigureTileRegions(this ModelBuilder b)
        {
            b.Entity<TileRegion>(e =>
            {
                e.ToTable("tile_regions");
                e.HasKey(x => x.TileId);
                e.Property(x => x.TileId).HasMaxLength(24);
                e.Property(x => x.CountryCode).HasMaxLength(2);
                e.Property(x => x.RegionCode).HasMaxLength(6);
                e.Property(x => x.GeoVersion).HasMaxLength(100);
                e.HasIndex(x => x.GeoVersion); // do znajdowania wierszy ze starej wersji granic
            });
        }
    }
}
