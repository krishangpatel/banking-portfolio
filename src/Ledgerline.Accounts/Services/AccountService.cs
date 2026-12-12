using FluentValidation;
using Ledgerline.Accounts.Data;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Entities;

namespace Ledgerline.Accounts.Services;

public sealed class AccountService(
    AccountsDbContext db,
    IValidator<OpenAccountRequest> validator,
    TimeProvider clock)
{
    public async Task<Account> OpenAsync(OpenAccountRequest request, CancellationToken ct)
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
        return account;
    }
}
