using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnBazr.Infrastructure.Persistence.Migrations
{
    /// <summary>Remembers which renewal reminder a business was last sent, and keeps the amounts on each payment for invoices.</summary>
    [DbContext(typeof(OnBazrDbContext))]
    [Migration("20261224170000_RenewalReminders")]
    public class RenewalReminders : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "RenewalReminderStage", table: "Businesses", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<long>(name: "BasePaise", table: "Payments", type: "bigint", nullable: false, defaultValue: 0L);
            migrationBuilder.AddColumn<int>(name: "GstPercent", table: "Payments", type: "int", nullable: false, defaultValue: 0);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "RenewalReminderStage", table: "Businesses");
            migrationBuilder.DropColumn(name: "BasePaise", table: "Payments");
            migrationBuilder.DropColumn(name: "GstPercent", table: "Payments");
        }
    }
}
