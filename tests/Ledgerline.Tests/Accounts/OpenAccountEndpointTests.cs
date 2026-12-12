using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ledgerline.Tests.Accounts;

// Rejected requests only: they never reach the database. The 201 path needs a
// real SQL Server: see Ledgerline.Integration.Tests/Accounts/OpenAccountTests.cs.
public sealed class OpenAccountEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Returns_400_with_an_error_for_each_bad_field()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/accounts", new
        {
            fullName = "Ada Lovelace",
            ssnLast4 = "1234",
            initialDeposit = -5
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(
            ["DateOfBirth", "InitialDeposit"],
            problem!.Errors.Keys.Order());
    }
}
