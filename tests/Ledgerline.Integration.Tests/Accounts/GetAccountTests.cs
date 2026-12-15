using System.Net;
using System.Net.Http.Json;
using Ledgerline.Accounts.Dtos;

namespace Ledgerline.Integration.Tests.Accounts;

[Collection(SqlServerCollection.Name)]
public sealed class GetAccountTests(SqlServerApiFactory factory)
{
    [Fact]
    public async Task The_Location_from_opening_an_account_returns_that_same_account()
    {
        var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/accounts", new
        {
            fullName = "Ada Lovelace",
            dateOfBirth = "1990-05-01",
            ssnLast4 = "1234",
            initialDeposit = 100.50m
        });
        var opened = await created.Content.ReadFromJsonAsync<AccountResponse>();

        // Follow the header rather than building the URL, so this fails if
        // the header ever points somewhere wrong.
        var response = await client.GetAsync(created.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(opened, await response.Content.ReadFromJsonAsync<AccountResponse>());
    }

    [Fact]
    public async Task Returns_no_personal_data()
    {
        var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/accounts", new
        {
            fullName = "Grace Hopper",
            dateOfBirth = "1985-12-09",
            ssnLast4 = "9876",
            initialDeposit = 0m
        });

        var body = await (await client.GetAsync(created.Headers.Location)).Content.ReadAsStringAsync();

        Assert.DoesNotContain("Grace", body);
        Assert.DoesNotContain("1985", body);
        Assert.DoesNotContain("9876", body);
    }

    [Theory]
    [InlineData("/accounts/00000000-0000-0000-0000-000000000001")] // no such account
    [InlineData("/accounts/banana")]                               // not an ID at all
    public async Task Returns_404_for_an_account_that_does_not_exist(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
