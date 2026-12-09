using Ledgerline.Api.Logging;
using Serilog;

// Startup logger: logs anything that stops the app from starting or running.
// It stays in Log.Logger for the whole run (preserveStaticLogger below), so
// the catch block can always log a crash; everything else uses the configured
// logger from DI. Not CreateBootstrapLogger(): that can only be frozen once
// per process, which breaks a second test host.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Sinks, levels and output format live in appsettings / environment
    // variables, not code — swapping Seq for Splunk or Application Insights
    // is a config change (ADR-0009). ReadFrom.Services lets DI-registered
    // sinks join in (the tests use this to capture log events).
    builder.Services.AddSerilog((services, configuration) => configuration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext(),
        preserveStaticLogger: true);

    builder.Services.AddControllers();
    // Microsoft's generator builds the OpenAPI document from endpoint
    // metadata; Swagger UI below only renders it (ADR-0010).
    builder.Services.AddOpenApi();

    // Phase 0: no real dependency checks yet (DB/Service Bus wiring lands in
    // later phases). This just proves the process is up and serving requests;
    // Phase 9 adds real liveness checks here per NFR-5.
    builder.Services.AddHealthChecks();

    var app = builder.Build();

    // Outermost, so the correlation ID scope is open for everything after it
    // — including the request-completed line that UseSerilogRequestLogging
    // writes once the rest of the pipeline returns.
    app.UseMiddleware<CorrelationIdMiddleware>();
    // Use this host's logger, not the static Log.Logger the middleware
    // defaults to — otherwise parallel test hosts write into each other's sinks.
    app.UseSerilogRequestLogging(options =>
        options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());

    // Development only: the API surface isn't advertised in a deployed
    // environment. docker compose runs as Development, so a reviewer still
    // gets both after `docker compose up`.
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi(); // /openapi/v1.json
        app.UseSwaggerUI(options =>
            options.SwaggerEndpoint("/openapi/v1.json", "Ledgerline API v1")); // /swagger
    }

    app.UseHttpsRedirection();

    app.UseAuthorization();

    app.MapControllers();
    app.MapHealthChecks("/health");

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    // HostAbortedException is how EF Core tooling (`dotnet ef`) stops the
    // host after grabbing its services — not a real failure.
    Log.Fatal(ex, "Ledgerline API terminated unexpectedly");
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}
