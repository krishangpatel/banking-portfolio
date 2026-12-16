namespace Ledgerline.Accounts.Verification;

public sealed class AccountVerificationOptions
{
    public const string SectionName = "AccountVerification";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);
}
