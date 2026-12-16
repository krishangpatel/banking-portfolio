# ADR-0012: Apply migrations at startup in local dev only

## Status

Accepted.

## Context

EF Core migrations are C# files describing schema changes. Nothing applies
them unless something runs them. Without that step, a fresh clone followed
by `docker compose up` starts the API against an empty database, and the
first `POST /accounts` fails with `Invalid object name 'AccountOwners'`.
That breaks the one-command local run.

Production needs the opposite: the schema is changed by a reviewed,
visible deploy step, not as a side effect of the app starting
(component inventory: "applied via CI/CD step, never run ad hoc").

## Decision

- The API calls `Database.MigrateAsync()` at startup only when the
  environment is Development **and** `Database:MigrateOnStartup` is `true`.
  The flag is set by `docker-compose.yml` and the `dotnet run` launch
  profiles. The test hosts also run as Development but don't set the
  flag, because they have no SQL Server to migrate.
- `docker-compose.yml` gives SQL Server a healthcheck (`SELECT 1` via
  `sqlcmd`), and the API waits for it (`condition: service_healthy`).
- The `DbContext` uses `EnableRetryOnFailure()` for transient faults at
  runtime.
- Outside Development, CI/CD applies migrations before deploying, using an
  EF Core migration bundle (Phase 13).

## Alternatives considered

- **Migrate in the Dockerfile (`RUN`).** Impossible: that runs at image
  build time, when no database exists. It would also tie the image to
  one database and put DB credentials into the build.
- **Migrate in the container entrypoint.** Works, but it's still startup
  migration, with extra plumbing: the runtime image has no SDK, so it
  needs a migration bundle. It also wouldn't run under `dotnet run`.
- **Startup migration in every environment.** The runtime DB user would
  need DDL rights (CREATE/ALTER), which a banking app's runtime identity
  shouldn't have. A failed migration would also show up as an app that
  won't start, not as a failed deploy. (Concurrent instances racing on a
  migration is less of a concern than it was: EF Core 9+ takes an
  application lock, `__EFMigrationsLock`, while migrating.)
- **A README step: run `dotnet ef database update` first.** Breaks the
  one-command run, and needs the EF tool installed.
- **Retry alone, no healthcheck.** Tested and rejected: with SQL Server
  not yet reachable, the connection error (host not found) isn't one EF
  treats as transient, so `MigrateAsync` gave up and the API exited.

## Consequences

- A fresh clone works with `docker compose up`. Verified on empty volumes:
  migration applied, `POST /accounts` returned `201`.
- Adding a module with its own `DbContext` means adding its own
  `MigrateAsync()` call in `Program.cs`.
- Explicit transactions must run inside `CreateExecutionStrategy()`,
  because `EnableRetryOnFailure` can't retry part of a user-started
  transaction. This matters from the Ledger phase on.
- The healthcheck uses the `sa` password, like the rest of the local stack.
  It is local-only.
