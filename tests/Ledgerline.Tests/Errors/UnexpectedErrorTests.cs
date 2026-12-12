using System.Net;
using System.Net.Http.Json;
using FluentValidation;
using FluentValidation.Results;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Api.Logging;
using Ledgerline.Tests.Logging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;

namespace Ledgerline.Tests.Errors;

// An exception nobody planned for (a bug, the database going down) must reach
// the logs in full and the client as a bare 500.
public sealed class UnexpectedErrorTests(CorrelationIdTests.ApiFactory factory)
    : IClassFixture<CorrelationIdTests.ApiFactory>
{
    private const string SecretDetail = "Login failed for user 'sa' on db-prod-01";

    [Fact]
    public async Task Returns_a_500_without_the_exception_details_and_logs_them()
    {
        var client = factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddScoped<IValidator<OpenAccountRequest>, ThrowingValidator>()))
            .CreateClient();

        var response = await client.PostAsJsonAsync("/accounts", new { fullName = "Ada Lovelace" });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(SecretDetail, body);
        Assert.Equal(500, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);

        // The header survives the handler clearing the response, so a caller
        // can still hand support the ID...
        var correlationId = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));

        // ...and support finds the full exception under it.
        Assert.Contains(factory.Sink.Events, e =>
            e.Level == LogEventLevel.Error &&
            e.Exception?.Message == SecretDetail &&
            e.Properties.TryGetValue(CorrelationIdMiddleware.LogPropertyName, out var value) &&
            value is ScalarValue { Value: string s } && s == correlationId);
    }

    private sealed class ThrowingValidator : AbstractValidator<OpenAccountRequest>
    {
        public override Task<ValidationResult> ValidateAsync(
            ValidationContext<OpenAccountRequest> context, CancellationToken cancellation = default) =>
            throw new InvalidOperationException(SecretDetail);
    }
}
