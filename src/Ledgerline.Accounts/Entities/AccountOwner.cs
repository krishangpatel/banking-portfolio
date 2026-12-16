namespace Ledgerline.Accounts.Entities;

public class AccountOwner
{
    public Guid Id { get; init; }
    public required string FullName { get; init; }
    public DateOnly DateOfBirth { get; init; }
    public required string SsnLast4 { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
}
