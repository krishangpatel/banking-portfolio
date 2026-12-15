namespace Ledgerline.Accounts.Dtos;

// Returned by both POST /accounts and GET /accounts/{id}, so a client sees the
// same account either way. Not the Account entity, which carries the owner's
// SSN digits. No owner details at all until Phase 2 adds login: the account ID
// isn't a secret, so it mustn't unlock personal data.
public sealed record AccountResponse(
    Guid Id,
    string Status,
    decimal InitialDeposit,
    DateTimeOffset CreatedAtUtc);
