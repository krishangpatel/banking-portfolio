namespace Ledgerline.Accounts.Verification;

/// <summary>
/// The identity check every account needs before it can be used (FR-1.2). A
/// real vendor would plug in by implementing this.
/// </summary>
public interface IIdentityVerificationProvider
{
    /// <summary>
    /// Returns the vendor's answer. "Doesn't match" is an answer, not an
    /// error. Throws only when there is no answer, such as
    /// <see cref="HttpRequestException"/> when the vendor is unreachable.
    /// </summary>
    Task<IdentityCheckResult> VerifyAsync(IdentityDetails identity, CancellationToken ct);
}

public sealed record IdentityDetails(string FullName, DateOnly DateOfBirth, string SsnLast4);

public enum IdentityCheckResult
{
    Verified,
    NotMatched
}
