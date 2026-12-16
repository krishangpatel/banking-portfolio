using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;

namespace Ledgerline.Integration.Tests;

// Runs the real API against a real SQL Server in a throwaway container
// (ADR-0007). One container per test run, shared by every test class in the
// collection below: starting SQL Server takes seconds, so not per test.
public sealed class SqlServerApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Same image as docker-compose.yml, so tests and local runs match.
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async Task InitializeAsync() => await _sqlServer.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Ledgerline", _sqlServer.GetConnectionString());

        // The app migrates the empty container on startup, the same way it
        // does under docker compose (ADR-0012). Every run therefore also
        // checks that the migrations apply cleanly to a real SQL Server.
        builder.UseSetting("Database:MigrateOnStartup", "true");

        // In effect off, so an account's status changes only when a test
        // makes it. The worker has its own test.
        builder.UseSetting("AccountVerification:PollInterval", "1.00:00:00");
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerApiFactory>
{
    public const string Name = "SQL Server";
}
