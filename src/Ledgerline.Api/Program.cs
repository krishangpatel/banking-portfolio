using FluentValidation;
using Ledgerline.Accounts.Data;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Services;
using Ledgerline.Accounts.Validators;
using Ledgerline.Accounts.Verification;
using Ledgerline.Api.Errors;
using Ledgerline.Api.Logging;
using Microsoft.EntityFrameworkCore;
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

    // Every error response uses the standard ProblemDetails JSON (RFC 9457).
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ValidationExceptionHandler>();

    builder.Services.AddSingleton(TimeProvider.System);

    // Accounts module
    // EnableRetryOnFailure retries SQL errors known to be transient (Azure
    // SQL failovers, a local container still booting) with backoff.
    builder.Services.AddDbContext<AccountsDbContext>(options => options.UseSqlServer(
        builder.Configuration.GetConnectionString("Ledgerline"),
        sql => sql
            .MigrationsHistoryTable("__EFMigrationsHistory_Accounts")
            .EnableRetryOnFailure()));
    builder.Services.AddScoped<IValidator<OpenAccountRequest>, OpenAccountValidator>();
    builder.Services.AddScoped<AccountService>();

    // Identity check, run in the background after an account is opened (ADR-0013)
    builder.Services.AddOptions<AccountVerificationOptions>()
        .BindConfiguration(AccountVerificationOptions.SectionName)
        .Validate(o => o.PollInterval > TimeSpan.Zero, "AccountVerification:PollInterval must be positive.")
        .ValidateOnStart();
    builder.Services.AddSingleton<IIdentityVerificationProvider, SimulatedIdentityVerificationProvider>();
    builder.Services.AddScoped<AccountVerificationService>();
    builder.Services.AddHostedService<AccountVerificationWorker>();

    // Phase 0: no real dependency checks yet (DB/Service Bus wiring lands in
    // later phases). This just proves the process is up and serving requests;
    // Phase 9 adds real liveness checks here per NFR-5.
    builder.Services.AddHealthChecks();

    var app = builder.Build();

    // Local runs only, so `docker compose up` works on a fresh clone. Outside
    // Development, CI/CD applies migrations as its own step before deploying
    // (Phase 13), so the running app never changes the schema. Opt-in, not
    // automatic in Development, because the test hosts run as Development and
    // have no SQL Server to migrate.
    if (app.Environment.IsDevelopment()
        && app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    {
        using var scope = app.Services.CreateScope();
        var accountsDb = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
        await accountsDb.Database.MigrateAsync();
    }

    // Outermost, so the correlation ID scope is open for everything after it
    // — including the request-completed line that UseSerilogRequestLogging
    // writes once the rest of the pipeline returns.
    app.UseMiddleware<CorrelationIdMiddleware>();
    // Use this host's logger, not the static Log.Logger the middleware
    // defaults to — otherwise parallel test hosts write into each other's sinks.
    app.UseSerilogRequestLogging(options =>
        options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
    // Inside the two above: the exception is logged with its correlation ID,
    // and the request log line records the 400/500 that was actually sent.
    // Exceptions that no IExceptionHandler takes become a logged 500 whose
    // body says only that an error occurred.
    app.UseExceptionHandler();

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
