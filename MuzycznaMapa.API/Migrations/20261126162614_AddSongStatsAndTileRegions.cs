using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MuzycznaMapa.API.Migrations
{
    /// <inheritdoc />
    public partial class AddSongStatsAndTileRegions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tile_regions",
                columns: table => new
                {
                    TileId = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    RegionCode = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true),
                    GeoVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tile_regions", x => x.TileId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tile_regions_GeoVersion",
                table: "tile_regions",
                column: "GeoVersion");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tile_regions");
        }
    }
}
