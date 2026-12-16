namespace Ledgerline.Accounts.Entities;

public class Account
{
    public Guid Id { get; init; }
    public Guid AccountOwnerId { get; init; }
    public AccountOwner? Owner { get; init; }

    // No Currency column: FR-1.3 fixes every account to USD, so the
    // simplest way to make that "schema-enforced, not user-configurable"
    // is to not give it a field to configure at all.
    public decimal InitialDepositAmount { get; init; }

    public AccountStatus Status { get; private set; } = AccountStatus.PendingVerification;
    public DateTimeOffset CreatedAtUtc { get; init; }

    // FR-1.2: an account can only leave PendingVerification once, in one
    // direction. These guards make that a property of the entity itself,
    // not something every caller has to remember to check.
    public void Activate()
    {
        if (Status != AccountStatus.PendingVerification)
        {
            throw new InvalidOperationException(
                $"Cannot activate an account in {Status} status.");
        }

        Status = AccountStatus.Active;
    }

    public void Reject()
    {
        if (Status != AccountStatus.PendingVerification)
        {
            throw new InvalidOperationException(
                $"Cannot reject an account in {Status} status.");
        }

        Status = AccountStatus.Rejected;
    }
}
