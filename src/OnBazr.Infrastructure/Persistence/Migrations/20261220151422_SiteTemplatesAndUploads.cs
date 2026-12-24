using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnBazr.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SiteTemplatesAndUploads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SiteContentJson",
                table: "Businesses",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SiteUpdatedAt",
                table: "Businesses",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TemplateId",
                table: "Businesses",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SiteContentJson",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "SiteUpdatedAt",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "TemplateId",
                table: "Businesses");
        }
    }
}
