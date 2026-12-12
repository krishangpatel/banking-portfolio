using System.Net.Http.Json;
using Ledgerline.Accounts.Data;
using Ledgerline.Accounts.Dtos;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ledgerline.Integration.Tests.Accounts;

[Collection(SqlServerCollection.Name)]
public sealed class AccountOwnerDeleteTests(SqlServerApiFactory factory)
{
    // SQL Server's error number for a statement that conflicts with a
    // foreign key constraint.
    private const int ForeignKeyViolation = 547;

    [Fact]
    public async Task Database_refuses_to_delete_an_owner_who_has_an_account()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/accounts", new
        {
            fullName = "Katherine Johnson",
            dateOfBirth = "1980-08-26",
            ssnLast4 = "4321",
            initialDeposit = 25m
        });
        var opened = await response.Content.ReadFromJsonAsync<OpenAccountResponse>();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        var ownerId = await db.Accounts
            .Where(a => a.Id == opened!.Id)
            .Select(a => a.AccountOwnerId)
            .SingleAsync();

        // ExecuteDeleteAsync sends the DELETE straight to SQL Server. Deleting
        // through a tracked entity would let EF Core refuse first, and then
        // this test would pass even without the constraint in the database.
        var ex = await Assert.ThrowsAsync<SqlException>(() =>
            db.AccountOwners.Where(o => o.Id == ownerId).ExecuteDeleteAsync());
        Assert.Equal(ForeignKeyViolation, ex.Number);

        Assert.True(await db.Accounts.AnyAsync(a => a.Id == opened!.Id));
    }
}
