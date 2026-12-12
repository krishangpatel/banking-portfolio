namespace Ledgerline.Accounts.Dtos;

// Not the Account entity itself, which would expose the owner's SSN digits.
public sealed record OpenAccountResponse(Guid Id, string Status);
