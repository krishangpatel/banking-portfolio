using System.Net;
using System.Net.Http.Json;
using Ledgerline.Accounts.Data;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ledgerline.Integration.Tests.Accounts;

// FR-1.1: a valid request returns 201 with a PendingVerification account.
// Rejected requests are covered without a database, in Ledgerline.Tests.
[Collection(SqlServerCollection.Name)]
public sealed class OpenAccountTests(SqlServerApiFactory factory)
{
    [Fact]
    public async Task Opens_a_PendingVerification_account_and_saves_it()
    {
        var before = DateTimeOffset.UtcNow;

        var response = await factory.CreateClient().PostAsJsonAsync("/accounts", new
        {
            fullName = "Ada Lovelace",
            dateOfBirth = "1990-05-01",
            ssnLast4 = "1234",
            initialDeposit = 100.50m
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AccountResponse>();
        Assert.Equal("PendingVerification", body!.Status);
        // CreatedAtAction writes a full URL (http://host/accounts/...): check the path.
        Assert.Equal($"/accounts/{body.Id}", response.Headers.Location?.AbsolutePath);

        // Read back through a fresh DbContext, so this checks what SQL Server
        // stored, not what EF Core still had in memory.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        var account = await db.Accounts
            .Include(a => a.Owner)
            .SingleAsync(a => a.Id == body.Id);

        Assert.Equal(AccountStatus.PendingVerification, account.Status);
        Assert.Equal(100.50m, account.InitialDepositAmount);
        Assert.InRange(account.CreatedAtUtc, before, DateTimeOffset.UtcNow);
        Assert.Equal("Ada Lovelace", account.Owner!.FullName);
        Assert.Equal(new DateOnly(1990, 5, 1), account.Owner.DateOfBirth);
        Assert.Equal("1234", account.Owner.SsnLast4);
    }

    [Fact]
    public async Task Does_not_return_the_ssn_digits()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/accounts", new
        {
            fullName = "Grace Hopper",
            dateOfBirth = "1985-12-09",
            ssnLast4 = "9876",
            initialDeposit = 0m
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain("9876", await response.Content.ReadAsStringAsync());
    }
}
