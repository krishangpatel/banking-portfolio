using Ledgerline.Accounts.Data;
using Ledgerline.Accounts.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace Ledgerline.Accounts.Verification;

/// <summary>
/// Checks every PendingVerification account once and records the answer. If
/// the provider gives no answer, the account stays pending for the next pass.
/// </summary>
public sealed class AccountVerificationService(
    AccountsDbContext db,
    IIdentityVerificationProvider provider,
    ILogger<AccountVerificationService> logger)
{
    // For short blips: up to 3 more tries, waiting about 0.2s, 0.4s and 0.8s.
    // Each try gets 5 seconds, so a provider that hangs can't block the worker.
    // Longer outages are covered by the next pass.
    private static readonly ResiliencePipeline Retry = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder()
                .Handle<HttpRequestException>()
                .Handle<TimeoutRejectedException>(),
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromMilliseconds(200),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true
        })
        .AddTimeout(TimeSpan.FromSeconds(5))
        .Build();

    public async Task VerifyPendingAsync(CancellationToken ct)
    {
        var pendingIds = await db.Accounts
            .Where(a => a.Status == AccountStatus.PendingVerification)
            .OrderBy(a => a.CreatedAtUtc)
            .Select(a => a.Id)
            .ToListAsync(ct);

        foreach (var id in pendingIds)
        {
            try
            {
                await VerifyAsync(id, ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Account {AccountId} was already verified by another worker", id);
            }
            // Per account, so one that keeps failing can't block the others.
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex,
                    "No identity check result for account {AccountId}; it stays pending until the next pass", id);
            }
            finally
            {
                // Forget this account, so a failed save isn't sent again
                // along with the next one.
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task VerifyAsync(Guid id, CancellationToken ct)
    {
        var account = await db.Accounts.Include(a => a.Owner).SingleAsync(a => a.Id == id, ct);
        if (account.Status != AccountStatus.PendingVerification)
        {
            return; // Another worker got to it after the list was read.
        }

        var owner = account.Owner!;
        var identity = new IdentityDetails(owner.FullName, owner.DateOfBirth, owner.SsnLast4);
        var result = await Retry.ExecuteAsync(
            async token => await provider.VerifyAsync(identity, token), ct);

        switch (result)
        {
            case IdentityCheckResult.Verified:
                account.Activate();
                break;
            case IdentityCheckResult.NotMatched:
                account.Reject();
                break;
            default:
                throw new InvalidOperationException($"Unknown identity check result: {result}.");
        }

        await db.SaveChangesAsync(ct);

        // The ID only: names and SSN digits don't belong in logs.
        logger.LogInformation("Account {AccountId} is now {AccountStatus}", id, account.Status);
    }
}
