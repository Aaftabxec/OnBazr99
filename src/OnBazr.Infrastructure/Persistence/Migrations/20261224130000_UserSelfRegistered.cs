using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnBazr.Infrastructure.Persistence.Migrations
{
    /// <summary>Marks accounts that signed themselves up. Existing accounts were all added by staff, so they get false.</summary>
    [DbContext(typeof(OnBazrDbContext))]
    [Migration("20261224130000_UserSelfRegistered")]
    public class UserSelfRegistered : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SelfRegistered",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SelfRegistered",
                table: "Users");
        }
    }
}
