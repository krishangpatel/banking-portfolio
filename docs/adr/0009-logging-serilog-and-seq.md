# ADR-0009: Structured logging with Serilog, Seq locally, from the start

## Status

Accepted

## Context

NFR-15 requires every request to be traceable end-to-end by a correlation
ID present on every log line. The original build plan put all logging in
Phase 9 (Observability), after eight phases of feature work. That was a
sequencing mistake: logging is a development tool as much as an operations
one, and log lines are best written by whoever writes the feature, in the
shape every other module uses. Retrofitting it later means touching every
module twice.

Two separate questions followed: which logging library, and where logs
are viewed locally — without breaking the "clone and `docker compose up`,
zero cost" rule (Hard Rule 8).

## Decision

- **Serilog** behind `Microsoft.Extensions.Logging`. Modules depend only
  on `ILogger<T>`; Serilog is configured once, in `Ledgerline.Api`.
  Sinks, levels and output format are configuration (`appsettings*.json`,
  environment variables), not code.
- **Correlation ID middleware** (`src/Ledgerline.Api/Logging/`), outermost
  in the pipeline. Accepts a caller's `X-Correlation-ID` only if it matches
  `^[A-Za-z0-9_-]{1,64}\z` (the value is attacker-controlled and lands in
  logs; `\z`, not `$`, because .NET's `$` also accepts a trailing
  newline), otherwise generates one. Opens a logging scope with it and echoes
  it on the response.
- **Seq** as the local log viewer, a container in `docker-compose.yml`
  (UI at `http://localhost:5341`, free Individual license, auth disabled
  because it's a single-developer local tool).
- **Application Insights** remains the cloud destination
  ([ADR-0003](0003-deployment-and-hosting.md)); its sink is added in
  Phase 9 alongside tracing.
- The **logging baseline moves to before Phase 1 chunk 2**. Phase 9 keeps
  tracing, metrics and deep health checks — the parts that need the
  outbox and consumers to exist before there's anything to observe.

## Alternatives considered

- **Plain `Microsoft.Extensions.Logging` with the built-in console
  provider.** No extra dependency, and scopes work. Rejected because
  there's no first-class way to ship structured events to a searchable
  store locally, and its JSON console output is clumsy to query. Serilog is
  what most .NET shops a reviewer will come from actually use.
- **Splunk (Splunk Free in Docker).** Common in banks and enterprise
  pharma, and genuinely recognizable on a resume. Rejected as the default:
  a much heavier container to put on every reviewer's `docker compose up`
  path, and nothing in the domain needs Splunk specifically — it needs
  "searchable structured logs, filterable by correlation ID." Because
  sinks are config, adding Splunk is the `Serilog.Sinks.Splunk` HEC sink
  plus one `WriteTo` entry, with no application code changes.
- **Grafana Loki / ELK.** Credible, but multi-container stacks with more
  setup than the problem warrants for a solo local environment.
- **Log files on disk.** Rejected: containers should write to stdout or a
  sink and let the platform own storage (12-factor), and files aren't
  searchable by correlation ID without extra tooling.
- **Relying only on ASP.NET Core's W3C `TraceId`.** It's generated per
  request and Phase 9's OpenTelemetry tracing will use it. A separate
  correlation ID is kept because a caller (another system, or support
  quoting a customer's error screen) can supply and receive it, and
  because it's carried explicitly onto audit records (NFR-15) and later
  onto outbox messages, where a short, stable business-facing ID is
  easier to work with than a trace context.

## Consequences

- Every log line from a request carries `CorrelationId`, including lines
  from modules that never see `HttpContext`. A test proves it on the
  request-completed event.
- The request-logging middleware is bound to the host's DI logger, not
  Serilog's static `Log.Logger`, and startup uses a plain logger rather
  than `CreateBootstrapLogger()`. Both choices exist so multiple test
  hosts can run in one process without sharing or freezing a global logger.
- EF Core's generated SQL is logged in Development only.
- One more container in the local stack (lightweight; starts in seconds).
