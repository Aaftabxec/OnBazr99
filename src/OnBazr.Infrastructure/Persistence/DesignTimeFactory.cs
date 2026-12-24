using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OnBazr.Infrastructure.Persistence;

/// <summary>Lets `dotnet ef` build the context without starting the API.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<OnBazrDbContext>
{
    public OnBazrDbContext CreateDbContext(string[] args)
    {
        var cs = Environment.GetEnvironmentVariable("ONBAZR_DB")
                 ?? "Server=localhost,1433;Database=OnBazrDev;User Id=sa;Password=Dev_Passw0rd!2026;TrustServerCertificate=True";
        return new OnBazrDbContext(new DbContextOptionsBuilder<OnBazrDbContext>().UseSqlServer(cs).Options);
    }
}
