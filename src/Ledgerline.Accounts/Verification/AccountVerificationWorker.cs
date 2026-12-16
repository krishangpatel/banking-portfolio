using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ledgerline.Accounts.Verification;

/// <summary>
/// Runs <see cref="AccountVerificationService"/> every few seconds for as long
/// as the API is up. Pending accounts are the to-do list, so a restart loses
/// nothing (ADR-0013).
/// </summary>
public sealed class AccountVerificationWorker(
    IServiceScopeFactory scopes,
    IOptions<AccountVerificationOptions> options,
    ILogger<AccountVerificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Waits one interval before the first pass. Passes never overlap: the
        // next wait starts only when the current pass is done.
        using var timer = new PeriodicTimer(options.Value.PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                // The worker lives as long as the app, but a DbContext
                // shouldn't: each pass gets its own, as each request does.
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider
                    .GetRequiredService<AccountVerificationService>()
                    .VerifyPendingAsync(stoppingToken);
            }
            // Must be caught: by default, an exception that escapes a
            // BackgroundService shuts down the whole API.
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Account verification pass failed; trying again at the next interval");
            }
        }
    }
}
