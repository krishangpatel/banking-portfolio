# Ledgerline

A core-banking backend (accounts, double-entry ledger, transfers, fraud/AML
review, reconciliation, audit) built to demonstrate enterprise .NET
engineering depth and systems design judgment. Full design docs — vision,
requirements, architecture diagrams, ADRs, the build plan — live in
[`docs/`](docs/).

**Status:** Phase 1 of 15 (Accounts module) — in progress.
This README will grow with each phase; the full quickstart, architecture
diagram, and demo walkthrough land in Phase 12 per
[docs/08-build-plan.md](docs/08-build-plan.md).

## Run it locally

```
docker compose up
```

Brings up the API, a SQL Server container, the Azure Service Bus
emulator (with its own dependent SQL Server instance), and Seq for logs. No cloud account or
`.env` file needed — `.env.example` documents the optional overrides.
The API waits until SQL Server is healthy, then applies EF Core migrations
itself, so a fresh clone gets its tables with no extra step. This happens
only in local Development; deployed environments migrate in CI/CD
([ADR-0012](docs/adr/0012-migrations-at-startup-in-local-dev-only.md)).

```
curl http://localhost:8080/health
```

Should return `200`. At this phase that only confirms the API process is
up — it doesn't check the database or Service Bus yet (that lands in
[Phase 9](docs/08-build-plan.md#phase-9--observability)).

## Run the tests

```
dotnet test
```

Runs both test projects. The integration tests start their own throwaway
SQL Server container, so Docker must be running; nothing else is shared
with the `docker compose` stack. Without Docker, run
`dotnet test tests/Ledgerline.Tests`. Why a real database rather than
mocks: [ADR-0007](docs/adr/0007-testing-strategy.md).

## API docs

Swagger UI at **http://localhost:8080/swagger**, rendering the OpenAPI
document at `/openapi/v1.json` (import that into Postman or Bruno if you
prefer). Both are Development-only; `docker compose` runs as Development.
Endpoints so far: `POST /accounts` (open an account) and
`GET /accounts/{id}`. Sample requests for both are in
[`src/Ledgerline.Api/Ledgerline.Api.http`](src/Ledgerline.Api/Ledgerline.Api.http). Why this setup: [ADR-0010](docs/adr/0010-openapi-generation-and-swagger-ui.md).

### Try the identity check

A new account starts as `PendingVerification`. Within about 5 seconds a
background worker runs a simulated identity check, and `GET /accounts/{id}`
shows the result. The last 4 SSN digits pick the outcome:

| `ssnLast4` | Outcome |
|---|---|
| `0000` | `Rejected` |
| `9999` | Provider unavailable: stays `PendingVerification` and is retried |
| anything else | `Active` |

Why a background worker:
[ADR-0013](docs/adr/0013-identity-check-in-a-background-worker.md).

## Logs

Structured logs (Serilog) go to the console and to Seq at
**http://localhost:5341**. Every response carries an `X-Correlation-ID`
header; search Seq for `CorrelationId = '<that value>'` to see every log
line from that request. Send your own `X-Correlation-ID` and it's echoed
back. In Development (including `docker compose`), EF Core's SQL is
logged too, once modules start talking to the database. Running outside
Docker with `dotnet run` ships to the same Seq if it's up
(`docker compose up seq`). Why Serilog + Seq:
[ADR-0009](docs/adr/0009-logging-serilog-and-seq.md).

## Solution layout

One project per module boundary from
[docs/04-architecture.md](docs/04-architecture.md), per
[ADR-0002](docs/adr/0002-modular-monolith-over-microservices.md):

```
src/
  Ledgerline.Api/              — the single deployable (ASP.NET Core Web API)
  Ledgerline.Accounts/
  Ledgerline.Ledger/
  Ledgerline.Transfers/
  Ledgerline.Fraud/
  Ledgerline.Compliance/
  Ledgerline.Audit/
  Ledgerline.Infrastructure/   — shared cross-cutting code, no module logic
tests/
  Ledgerline.Tests/              — no database needed: unit tests, rejected requests
  Ledgerline.Integration.Tests/  — real SQL Server via Testcontainers (needs Docker)
```

Inside a module, code is grouped by role. Folders are added when a module
needs them; `Ledgerline.Accounts` is the first:

```
Ledgerline.Accounts/
  Data/         — DbContext and EF Core migrations
  Dtos/         — API request and response shapes
  Entities/     — domain objects and their business rules
  Services/     — operations the API calls
  Validators/   — input validation rules
  Verification/ — identity check: provider, retries, background worker
```

Each module references `Infrastructure` only — never another module — so
the boundary is real at the project-reference level even before Phase 10
adds an automated architecture fitness test on top of it.
