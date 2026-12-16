namespace Ledgerline.Accounts.Verification;

/// <summary>
/// Stands in for a real vendor. Nothing is checked: the SSN digits pick the
/// outcome, so each one can be shown on demand.
/// </summary>
public sealed class SimulatedIdentityVerificationProvider : IIdentityVerificationProvider
{
    public const string NotMatchedSsn = "0000";
    public const string UnavailableSsn = "9999";

    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(100);

    public async Task<IdentityCheckResult> VerifyAsync(IdentityDetails identity, CancellationToken ct)
    {
        await Task.Delay(Latency, ct);

        return identity.SsnLast4 switch
        {
            NotMatchedSsn => IdentityCheckResult.NotMatched,
            UnavailableSsn => throw new HttpRequestException("Simulated identity provider is unavailable."),
            _ => IdentityCheckResult.Verified
        };
    }
}
