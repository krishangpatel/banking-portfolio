using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ledgerline.Accounts.Data;

// Lets `dotnet ef migrations add` run directly against this project,
// without needing to spin up the whole Api host just to read the model.
// Only used at design time (generating migrations) — the real app wires
// AccountsDbContext up itself, in Ledgerline.Api's Program.cs.
public class AccountsDbContextFactory : IDesignTimeDbContextFactory<AccountsDbContext>
{
    public AccountsDbContext CreateDbContext(string[] args)
    {
        // Prefers MSSQL_SA_PASSWORD, the same variable docker-compose.yml
        // reads, so this can't silently drift from whatever's actually
        // running — see .env.example if you've overridden it.
        var password = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD") ?? "Ledger_Dev2026!";
        var connectionString = Environment.GetEnvironmentVariable("LEDGERLINE_DB_CONNECTION")
            ?? $"Server=localhost,1433;Database=Ledgerline;User Id=sa;Password={password};TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<AccountsDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory_Accounts"));

        return new AccountsDbContext(optionsBuilder.Options);
    }
}
