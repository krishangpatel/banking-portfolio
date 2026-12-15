using Ledgerline.Accounts.Entities;

namespace Ledgerline.Tests.Accounts;

// FR-1.2: an account leaves PendingVerification once, to Active or Rejected,
// and never changes between those two.
public sealed class AccountStatusTests
{
    [Fact]
    public void Starts_as_PendingVerification() =>
        Assert.Equal(AccountStatus.PendingVerification, new Account().Status);

    [Fact]
    public void Activate_makes_a_pending_account_Active()
    {
        var account = new Account();

        account.Activate();

        Assert.Equal(AccountStatus.Active, account.Status);
    }

    [Fact]
    public void Reject_makes_a_pending_account_Rejected()
    {
        var account = new Account();

        account.Reject();

        Assert.Equal(AccountStatus.Rejected, account.Status);
    }

    [Fact]
    public void An_Active_account_cannot_change_again()
    {
        var account = new Account();
        account.Activate();

        Assert.Throws<InvalidOperationException>(account.Activate);
        Assert.Throws<InvalidOperationException>(account.Reject);
        Assert.Equal(AccountStatus.Active, account.Status);
    }

    [Fact]
    public void A_Rejected_account_cannot_change_again()
    {
        var account = new Account();
        account.Reject();

        Assert.Throws<InvalidOperationException>(account.Activate);
        Assert.Throws<InvalidOperationException>(account.Reject);
        Assert.Equal(AccountStatus.Rejected, account.Status);
    }
}
