using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MuzycznaMapa.API.Migrations
{
    /// <inheritdoc />
    public partial class AddSongStats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Songs",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegionCode",
                table: "Songs",
                type: "character varying(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "country_song_stats",
                columns: table => new
                {
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    VideoId = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_country_song_stats", x => new { x.CountryCode, x.VideoId });
                });

            migrationBuilder.CreateTable(
                name: "region_song_stats",
                columns: table => new
                {
                    RegionCode = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    VideoId = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_region_song_stats", x => new { x.RegionCode, x.VideoId });
                });

            migrationBuilder.CreateTable(
                name: "videos",
                columns: table => new
                {
                    VideoId = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsAvailable = table.Column<bool>(type: "boolean", nullable: false),
                    TitleCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_videos", x => x.VideoId);
                });

            migrationBuilder.CreateTable(
                name: "world_song_stats",
                columns: table => new
                {
                    VideoId = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_world_song_stats", x => x.VideoId);
                });

            migrationBuilder.CreateIndex(
                name: "ix_country_song_stats_rank",
                table: "country_song_stats",
                columns: new[] { "CountryCode", "Count", "VideoId" },
                descending: new[] { false, true, false });

            migrationBuilder.CreateIndex(
                name: "IX_region_song_stats_CountryCode",
                table: "region_song_stats",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "ix_region_song_stats_rank",
                table: "region_song_stats",
                columns: new[] { "RegionCode", "Count", "VideoId" },
                descending: new[] { false, true, false });

            migrationBuilder.CreateIndex(
                name: "ix_world_song_stats_rank",
                table: "world_song_stats",
                columns: new[] { "Count", "VideoId" },
                descending: new[] { true, false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "country_song_stats");

            migrationBuilder.DropTable(
                name: "region_song_stats");

            migrationBuilder.DropTable(
                name: "videos");

            migrationBuilder.DropTable(
                name: "world_song_stats");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Songs");

            migrationBuilder.DropColumn(
                name: "RegionCode",
                table: "Songs");
        }
    }
}
