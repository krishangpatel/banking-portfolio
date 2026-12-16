using System.Net.Http.Json;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Verification;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Ledgerline.Integration.Tests.Accounts;

// FR-1.2. Most tests run one pass by hand; SqlServerApiFactory keeps the
// background worker from running during them.
[Collection(SqlServerCollection.Name)]
public sealed class AccountVerificationTests(SqlServerApiFactory factory)
{
    private const string VerifiedSsn = "1234";

    [Theory]
    [InlineData(VerifiedSsn, "Active")]
    [InlineData(SimulatedIdentityVerificationProvider.NotMatchedSsn, "Rejected")]
    [InlineData(SimulatedIdentityVerificationProvider.UnavailableSsn, "PendingVerification")]
    public async Task A_pass_records_the_answer_or_leaves_the_account_pending(string ssnLast4, string expected)
    {
        var id = await OpenAccount(ssnLast4);

        await RunOnePass(new SimulatedIdentityVerificationProvider());

        Assert.Equal(expected, await GetStatus(id));
    }

    [Fact]
    public async Task One_failing_account_does_not_block_the_next()
    {
        var failing = await OpenAccount(SimulatedIdentityVerificationProvider.UnavailableSsn);
        var next = await OpenAccount(VerifiedSsn);

        await RunOnePass(new SimulatedIdentityVerificationProvider());

        Assert.Equal("PendingVerification", await GetStatus(failing));
        Assert.Equal("Active", await GetStatus(next));
    }

    [Fact]
    public async Task A_short_provider_failure_is_retried_within_the_same_pass()
    {
        // Clears accounts left by other tests, so the failures hit this one.
        await RunOnePass(new StubProvider((_, _) => Task.FromResult(IdentityCheckResult.Verified)));
        var id = await OpenAccount(VerifiedSsn);

        await RunOnePass(new StubProvider((call, _) => call <= 2
            ? throw new HttpRequestException("Blip.")
            : Task.FromResult(IdentityCheckResult.Verified)));

        Assert.Equal("Active", await GetStatus(id));
    }

    [Fact]
    public async Task A_second_worker_cannot_overwrite_the_first_ones_answer()
    {
        await RunOnePass(new StubProvider((_, _) => Task.FromResult(IdentityCheckResult.Verified)));
        var id = await OpenAccount(VerifiedSsn);

        // While this worker waits for its answer, another one rejects the account.
        await RunOnePass(new StubProvider(async (_, _) =>
        {
            await RunOnePass(new StubProvider((_, _) => Task.FromResult(IdentityCheckResult.NotMatched)));
            return IdentityCheckResult.Verified;
        }));

        Assert.Equal("Rejected", await GetStatus(id));
    }

    [Fact]
    public async Task The_background_worker_verifies_a_new_account_on_its_own()
    {
        await using var withWorker = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("AccountVerification:PollInterval", "00:00:00.100"));
        withWorker.CreateClient();
        var id = await OpenAccount(VerifiedSsn);

        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (await GetStatus(id) != "Active" && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(100);
        }

        Assert.Equal("Active", await GetStatus(id));
    }

    private async Task<Guid> OpenAccount(string ssnLast4)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/accounts", new
        {
            fullName = "Ada Lovelace",
            dateOfBirth = "1990-05-01",
            ssnLast4,
            initialDeposit = 100m
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountResponse>())!.Id;
    }

    private async Task<string> GetStatus(Guid id) =>
        (await factory.CreateClient().GetFromJsonAsync<AccountResponse>($"/accounts/{id}"))!.Status;

    private async Task RunOnePass(IIdentityVerificationProvider provider)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var service = ActivatorUtilities.CreateInstance<AccountVerificationService>(scope.ServiceProvider, provider);
        await service.VerifyPendingAsync(CancellationToken.None);
    }

    private sealed class StubProvider(Func<int, CancellationToken, Task<IdentityCheckResult>> answer)
        : IIdentityVerificationProvider
    {
        private int _calls;

        public Task<IdentityCheckResult> VerifyAsync(IdentityDetails identity, CancellationToken ct) =>
            answer(++_calls, ct);
    }
}
