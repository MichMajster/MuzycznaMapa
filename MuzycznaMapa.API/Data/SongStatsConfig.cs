using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Models;

namespace MuzycznaMapa.API.Data
{
    public static class StatsModelConfig
    {
        // Wywołaj w AppDbContext.OnModelCreating: modelBuilder.ConfigureStats();
        // Wymaga EF Core 7+ (IsDescending przy indeksach).
        public static void ConfigureStats(this ModelBuilder b)
        {
            // --- Song: kraj i region ustalane raz, przy zapisie ---
            b.Entity<Song>(e =>
            {
                e.Property(s => s.CountryCode).HasMaxLength(2);
                e.Property(s => s.RegionCode).HasMaxLength(6);
                e.HasIndex(s => s.TileId); // zapytania paczek kafelków
            });

            // --- filmy (tytuły) ---
            b.Entity<Video>(e =>
            {
                e.ToTable("videos");
                e.HasKey(x => x.VideoId);
                e.Property(x => x.VideoId).HasMaxLength(11);
                e.Property(x => x.Title).HasMaxLength(300);
            });

            // --- świat ---
            b.Entity<WorldSongStat>(e =>
            {
                e.ToTable("world_song_stats");
                e.HasKey(x => x.VideoId);
                e.Property(x => x.VideoId).HasMaxLength(11);
                // ranking: ORDER BY Count DESC, VideoId LIMIT n -> skan samego indeksu
                e.HasIndex(x => new { x.Count, x.VideoId })
                    .IsDescending(true, false)
                    .HasDatabaseName("ix_world_song_stats_rank");   //ix -> index !!!!
            });

            // --- kraj ---
            b.Entity<CountrySongStat>(e =>
            {
                e.ToTable("country_song_stats");
                e.HasKey(x => new { x.CountryCode, x.VideoId }); // też cel ON CONFLICT przy UPSERT
                e.Property(x => x.CountryCode).HasMaxLength(2);
                e.Property(x => x.VideoId).HasMaxLength(11);
                e.HasIndex(x => new { x.CountryCode, x.Count, x.VideoId })
                    .IsDescending(false, true, false)
                    .HasDatabaseName("ix_country_song_stats_rank");
            });

            // --- region ---
            b.Entity<RegionSongStat>(e =>
            {
                e.ToTable("region_song_stats");
                e.HasKey(x => new { x.RegionCode, x.VideoId });
                e.Property(x => x.RegionCode).HasMaxLength(6);
                e.Property(x => x.CountryCode).HasMaxLength(2);
                e.Property(x => x.VideoId).HasMaxLength(11);
                e.HasIndex(x => new { x.RegionCode, x.Count, x.VideoId })
                    .IsDescending(false, true, false)
                    .HasDatabaseName("ix_region_song_stats_rank");
                e.HasIndex(x => x.CountryCode); // np. "wszystkie regiony kraju"
            });
        }
    }
}