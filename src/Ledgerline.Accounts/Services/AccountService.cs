using FluentValidation;
using Ledgerline.Accounts.Data;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ledgerline.Accounts.Services;

// Returns DTOs, never entities: Account stays inside this module.
public sealed class AccountService(
    AccountsDbContext db,
    IValidator<OpenAccountRequest> validator,
    TimeProvider clock)
{
    public async Task<AccountResponse> OpenAsync(OpenAccountRequest request, CancellationToken ct)
    {
        // Validated here, not in the controller, so no caller can skip it.
        await validator.ValidateAndThrowAsync(request, ct);

        var now = clock.GetUtcNow();

        // The ! and .Value are safe: the validator rejected nulls above.
        var account = new Account
        {
            InitialDepositAmount = request.InitialDeposit!.Value,
            CreatedAtUtc = now,
            Owner = new AccountOwner
            {
                FullName = request.FullName!,
                DateOfBirth = request.DateOfBirth!.Value,
                SsnLast4 = request.SsnLast4!,
                CreatedAtUtc = now
            }
        };

        // Adds the owner too; SaveChanges writes both rows in one transaction.
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return ToResponse(account);
    }

    // Null when there is no such account.
    public async Task<AccountResponse?> GetAsync(Guid id, CancellationToken ct)
    {
        // Read-only, so EF Core doesn't need to track changes to it.
        var account = await db.Accounts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == id, ct);

        return account is null ? null : ToResponse(account);
    }

    // The one place an Account becomes an AccountResponse, so POST and GET
    // can't drift apart.
    private static AccountResponse ToResponse(Account account) => new(
        account.Id,
        account.Status.ToString(),
        account.InitialDepositAmount,
        account.CreatedAtUtc);
}
