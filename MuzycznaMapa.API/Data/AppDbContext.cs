using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Models;

namespace MuzycznaMapa.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Song> Songs => Set<Song>();
    // nowe tabele (krok 1)
    public DbSet<Video> Videos => Set<Video>();
    public DbSet<WorldSongStat> WorldSongStats => Set<WorldSongStat>();
    public DbSet<CountrySongStat> CountrySongStats => Set<CountrySongStat>();
    public DbSet<RegionSongStat> RegionSongStats => Set<RegionSongStat>();

    

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Indeks na TileId błyskawicznie przyspiesza wyszukiwanie po kafelku
        modelBuilder.ConfigureStats();
        modelBuilder.ConfigureTileRegions();
    }
}