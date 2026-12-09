using System.Collections.Concurrent;
using Ledgerline.Api.Logging;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;

namespace Ledgerline.Tests.Logging;

public sealed class CorrelationIdTests(CorrelationIdTests.ApiFactory factory) : IClassFixture<CorrelationIdTests.ApiFactory>
{
    [Fact]
    public async Task Generates_an_id_when_the_caller_sends_none()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        var id = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));
        Assert.Matches("^[0-9a-f]{32}$", id);
    }

    [Fact]
    public async Task Echoes_a_well_formed_caller_supplied_id()
    {
        var response = await SendWithCorrelationId("support-ticket-4821");

        var id = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));
        Assert.Equal("support-ticket-4821", id);
    }

    [Theory]
    [InlineData("has spaces")]
    [InlineData(@"back\slash")]
    [InlineData("<script>")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")] // 65 chars, over the 64 limit
    public async Task Replaces_a_malformed_caller_supplied_id(string incoming)
    {
        var response = await SendWithCorrelationId(incoming);

        var id = Assert.Single(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName));
        Assert.NotEqual(incoming, id);
        Assert.Matches("^[0-9a-f]{32}$", id);
    }

    // HTTP clients refuse to send a header containing a newline, so this is
    // checked on the resolver directly. "abc\n" is the case a $ anchor misses.
    [Theory]
    [InlineData("abc\n")]
    [InlineData("abc\r\n")]
    [InlineData("injected\nfake-log-line")]
    public void Rejects_ids_containing_newlines(string incoming)
    {
        var id = CorrelationIdMiddleware.ResolveCorrelationId(incoming);

        Assert.NotEqual(incoming, id);
        Assert.Matches("^[0-9a-f]{32}$", id);
    }

    [Fact]
    public async Task Request_log_event_carries_the_correlation_id()
    {
        var correlationId = Guid.NewGuid().ToString("N");

        await SendWithCorrelationId(correlationId);

        // Written by UseSerilogRequestLogging after the pipeline returns —
        // proves the scope is still open at the outermost point of the request.
        Assert.Contains(factory.Sink.Events, e =>
            e.MessageTemplate.Text.StartsWith("HTTP ") &&
            e.Properties.TryGetValue(CorrelationIdMiddleware.LogPropertyName, out var value) &&
            value is ScalarValue { Value: string s } && s == correlationId);
    }

    private Task<HttpResponseMessage> SendWithCorrelationId(string correlationId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, correlationId);
        return factory.CreateClient().SendAsync(request);
    }

    public sealed class ApiFactory : WebApplicationFactory<Program>
    {
        public CapturingSink Sink { get; } = new();

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services => services.AddSingleton<ILogEventSink>(Sink));
    }

    public sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
