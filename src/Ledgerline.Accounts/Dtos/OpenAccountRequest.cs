namespace Ledgerline.Accounts.Dtos;

// Everything is nullable so a field missing from the JSON arrives as null and
// the validator can reject it. A plain DateOnly would silently become
// 0001-01-01, which passes the 18+ check.
public sealed record OpenAccountRequest(
    string? FullName,
    DateOnly? DateOfBirth,
    string? SsnLast4,
    decimal? InitialDeposit);
