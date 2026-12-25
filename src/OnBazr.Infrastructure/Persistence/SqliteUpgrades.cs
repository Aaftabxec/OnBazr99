using Microsoft.EntityFrameworkCore;

namespace OnBazr.Infrastructure.Persistence;

/// <summary>
/// SQLite is a temporary option that creates its schema with EnsureCreated, which never alters an existing database.
/// New tables are added here with idempotent statements so an already-created database keeps working.
/// </summary>
public static class SqliteUpgrades
{
    public static async Task ApplyAsync(OnBazrDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "BusinessMembers" (
                "BusinessId" TEXT NOT NULL,
                "UserId" TEXT NOT NULL,
                "AddedAt" INTEGER NOT NULL,
                CONSTRAINT "PK_BusinessMembers" PRIMARY KEY ("BusinessId", "UserId"),
                CONSTRAINT "FK_BusinessMembers_Businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES "Businesses" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_BusinessMembers_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT)
            """, ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_BusinessMembers_UserId\" ON \"BusinessMembers\" (\"UserId\")", ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "BusinessRequests" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_BusinessRequests" PRIMARY KEY,
                "RequesterUserId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "Subdomain" TEXT NOT NULL,
                "CategoryId" TEXT NOT NULL,
                "Area" TEXT NOT NULL,
                "Tagline" TEXT NOT NULL,
                "HostingMode" TEXT NOT NULL,
                "ExternalUrl" TEXT NULL,
                "Message" TEXT NOT NULL,
                "Status" TEXT NOT NULL,
                "ReviewNote" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                "ReviewedAt" INTEGER NULL,
                "BusinessId" TEXT NULL,
                CONSTRAINT "FK_BusinessRequests_Categories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_BusinessRequests_Users_RequesterUserId" FOREIGN KEY ("RequesterUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT)
            """, ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_BusinessRequests_CategoryId\" ON \"BusinessRequests\" (\"CategoryId\")", ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_BusinessRequests_RequesterUserId\" ON \"BusinessRequests\" (\"RequesterUserId\")", ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_BusinessRequests_Status_CreatedAt\" ON \"BusinessRequests\" (\"Status\", \"CreatedAt\")", ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "Payments" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Payments" PRIMARY KEY,
                "BusinessId" TEXT NOT NULL,
                "PaidByUserId" TEXT NOT NULL,
                "AmountPaise" INTEGER NOT NULL,
                "BasePaise" INTEGER NOT NULL DEFAULT 0,
                "GstPercent" INTEGER NOT NULL DEFAULT 0,
                "Currency" TEXT NOT NULL,
                "Provider" TEXT NOT NULL,
                "ProviderOrderId" TEXT NOT NULL,
                "ProviderPaymentId" TEXT NULL,
                "Status" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                "PaidAt" INTEGER NULL,
                CONSTRAINT "FK_Payments_Businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES "Businesses" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Payments_Users_PaidByUserId" FOREIGN KEY ("PaidByUserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT)
            """, ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Payments_BusinessId\" ON \"Payments\" (\"BusinessId\")", ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Payments_PaidByUserId\" ON \"Payments\" (\"PaidByUserId\")", ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Payments_ProviderOrderId\" ON \"Payments\" (\"ProviderOrderId\")", ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "Orders" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY,
                "BusinessId" TEXT NOT NULL,
                "CustomerName" TEXT NOT NULL,
                "Phone" TEXT NOT NULL,
                "Address" TEXT NULL,
                "Note" TEXT NULL,
                "ItemsJson" TEXT NOT NULL,
                "TotalPaise" INTEGER NULL,
                "Status" TEXT NOT NULL,
                "CreatedAt" INTEGER NOT NULL,
                "UpdatedAt" INTEGER NOT NULL,
                CONSTRAINT "FK_Orders_Businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES "Businesses" ("Id") ON DELETE CASCADE)
            """, ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_Orders_BusinessId\" ON \"Orders\" (\"BusinessId\")", ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "CallLogs" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CallLogs" PRIMARY KEY,
                "BusinessId" TEXT NOT NULL,
                "CalledByUserId" TEXT NOT NULL,
                "CalledBy" TEXT NOT NULL,
                "CalledOn" INTEGER NOT NULL,
                "Phone" TEXT NOT NULL,
                "Remark" TEXT NOT NULL,
                CONSTRAINT "FK_CallLogs_Businesses_BusinessId" FOREIGN KEY ("BusinessId") REFERENCES "Businesses" ("Id") ON DELETE CASCADE)
            """, ct);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_CallLogs_BusinessId\" ON \"CallLogs\" (\"BusinessId\")", ct);

        // SQLite has no "ADD COLUMN IF NOT EXISTS", so check the table first.
        var hasPasswordColumn = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('Users') WHERE name = 'PasswordHash'")
            .SingleAsync(ct) > 0;
        if (!hasPasswordColumn)
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Users\" ADD COLUMN \"PasswordHash\" TEXT NULL", ct);

        async Task AddColumnIfMissing(string table, string column, string definition)
        {
            var has = await db.Database
                .SqlQueryRaw<int>($"SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('{table}') WHERE name = '{column}'")
                .SingleAsync(ct) > 0;
            if (!has) await db.Database.ExecuteSqlRawAsync($"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}", ct);
        }
        await AddColumnIfMissing("Businesses", "RenewalReminderStage", "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissing("Payments", "BasePaise", "INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissing("Payments", "GstPercent", "INTEGER NOT NULL DEFAULT 0");

        var hasSelfColumn = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('Users') WHERE name = 'SelfRegistered'")
            .SingleAsync(ct) > 0;
        if (!hasSelfColumn)
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Users\" ADD COLUMN \"SelfRegistered\" INTEGER NOT NULL DEFAULT 0", ct);
    }
}
