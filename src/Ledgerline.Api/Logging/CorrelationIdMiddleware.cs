using System.Text.RegularExpressions;

namespace Ledgerline.Api.Logging;

/// <summary>
/// Gives every request a correlation ID and puts it in a logging scope, so
/// every log line written while handling the request carries it — including
/// lines written deep inside modules that never see the HTTP request (NFR-15).
/// The ID is echoed back in the response header so a caller (or support,
/// from a customer's error screen) can hand it over and find the logs.
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string LogPropertyName = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context.Request.Headers[HeaderName].ToString());

        context.TraceIdentifier = correlationId;
        // Added as the response starts, not now: the exception handler clears
        // all headers before writing an error, and a 500 is exactly the
        // response a caller needs the ID for.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // Provider-agnostic: modules depend on ILogger<T>, not Serilog. Serilog
        // (with Enrich.FromLogContext) turns scope entries into log properties.
        using (logger.BeginScope(new Dictionary<string, object> { [LogPropertyName] = correlationId }))
        {
            await next(context);
        }
    }

    /// <summary>
    /// A client-supplied ID is accepted only if it's short and plain. The value
    /// is attacker-controlled and ends up in logs, so anything else (log
    /// injection via newlines, oversized values) is replaced with a fresh ID.
    /// </summary>
    internal static string ResolveCorrelationId(string? incoming) =>
        !string.IsNullOrEmpty(incoming) && SafeId().IsMatch(incoming)
            ? incoming
            : Guid.NewGuid().ToString("N");

    // \z, not $: in .NET, $ also matches just before a trailing newline.
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,64}\z")]
    private static partial Regex SafeId();
}
