using Microsoft.EntityFrameworkCore;
using MuzycznaMapa.API.Data; // AppDbContext
using MuzycznaMapa.API.Services;


var builder = WebApplication.CreateBuilder(args);

// rejestracja PostgreSQL
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// kontrolery i CORS (React)
builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IGeoResolver, GeoJsonRegionResolver>();
builder.Services.AddScoped<TileRegionService>();
builder.Services.AddHttpClient<VideoService>();
builder.Services.AddScoped<StatsRebuildService>();
builder.Services.AddScoped<SongStatsService>();


builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReact", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();
app.Services.GetRequiredService<IGeoResolver>(); // wczytaj granice przy starcie, nie przy 1. zapytaniu

app.UseRouting();
app.UseCors("AllowReact");
app.UseAuthorization();

app.MapControllers();

app.Run();


//docker run --name muzyczna-baza -e POSTGRES_PASSWORD=twoje_haslo -p 5433:5432 -v pgdata-mm:/var/lib/postgresql -d postgres

//dotnet ef database update