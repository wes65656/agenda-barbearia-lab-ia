using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AgendaBarbearia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogServices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    PriceInCents = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogServices", x => x.Id);
                    table.CheckConstraint("CK_CatalogServices_DisplayOrder", "\"DisplayOrder\" >= 0");
                    table.CheckConstraint("CK_CatalogServices_DurationMinutes", "\"DurationMinutes\" > 0 AND \"DurationMinutes\" % 30 = 0");
                    table.CheckConstraint("CK_CatalogServices_PriceInCents", "\"PriceInCents\" IS NULL OR \"PriceInCents\" >= 0");
                });

            migrationBuilder.InsertData(
                table: "CatalogServices",
                columns: new[] { "Id", "Description", "DisplayOrder", "DurationMinutes", "IsActive", "Name", "PriceInCents" },
                values: new object[,]
                {
                    { new Guid("10000000-0000-0000-0000-000000000001"), null, 0, 30, true, "Corte", null },
                    { new Guid("10000000-0000-0000-0000-000000000002"), null, 1, 30, true, "Barba", null },
                    { new Guid("10000000-0000-0000-0000-000000000003"), null, 2, 60, true, "Corte + barba", null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogServices_IsActive_DisplayOrder_Name",
                table: "CatalogServices",
                columns: new[] { "IsActive", "DisplayOrder", "Name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogServices");
        }
    }
}
