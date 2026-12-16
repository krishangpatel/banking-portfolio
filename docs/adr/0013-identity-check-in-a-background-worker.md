# ADR-0013: Run the identity check in a background worker

## Status

Accepted.

## Context

An account must pass a simulated identity check before it can be used
(FR-1.2). The check calls an outside provider, which can be slow or down.
An outage there shouldn't lose a customer's application.

## Decision

- `POST /accounts` saves the account as `PendingVerification` and returns
  `201` without waiting for the check.
- `AccountVerificationWorker`, a `BackgroundService` inside the API, looks
  for pending accounts every 5 seconds (`AccountVerification:PollInterval`)
  and asks the provider about each one.

| Provider's response | Account becomes | Log level |
|---|---|---|
| Verified | `Active` | Information |
| Doesn't match | `Rejected` | Information: an answer, not an error |
| No answer | stays `PendingVerification`, tried again next pass | Warning |

- Each call gets a 5-second timeout and up to 3 quick retries (Polly), for
  short blips. The next pass covers longer outages.
- `Account.Status` is an EF Core concurrency token, so if two API instances
  check the same account, only the first answer is saved.

## Alternatives considered

- **Check inside `POST /accounts`.** The client waits on a slow provider.
  If the check runs before the save, an outage loses the application; if
  it runs after, nothing tries again.
- **In-memory queue.** A restart empties it, and those accounts stay
  pending forever. With polling, the pending rows are the to-do list.
- **Service Bus message.** Durable, but messaging arrives in Phase 5, and
  polling one table is enough at this scale.
- **Circuit breaker around the provider.** Not added: one worker makes one
  call at a time, so requests can't pile up during an outage.

## Consequences

- An account becomes usable a few seconds after it is opened. Clients see
  the change through `GET /accounts/{id}`.
- A small query runs every 5 seconds even when nothing is pending.
- Two instances may both call the provider for one account. That is
  harmless here, but a real vendor may charge per call; claiming rows
  before calling would prevent it.
- An account whose check never gets an answer is retried forever, with a
  warning each time. A real system would stop after a limit and alert
  someone.
- During a long outage with many pending accounts, a pass is slow, because
  every account uses up its retries.
