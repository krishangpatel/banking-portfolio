# ADR-0011: Plain service classes over MediatR

## Status

Accepted. Replaces the Mediator pattern in the original Phase 1 design.

## Context

The design had controllers send command objects through MediatR, which
finds the matching handler. The main reason was audit: FR-7.1 requires a
record of every state change, and a pipeline behavior (code MediatR runs
around every handler) could write it automatically.

When the first operation, opening an account, was built, that meant a
command, a handler and a pipeline behavior to do what one method call does.

## Decision

Controllers call a plain service class per module, such as
`AccountService`. Each service method validates its own input. A module
that needs another module calls that module's public service interface.
MediatR is removed.

## Alternatives considered

- **Keep MediatR.** Validation and audit would run without anyone
  remembering to call them, and each operation would stay in its own
  class. Rejected because this system has few operations, and the
  indirection hides the call path: "Go to Definition" on `Send` doesn't
  lead to the handler.
- **Validate in the controller, or with an endpoint filter.** Rejected
  because a non-HTTP caller, such as a background job, would skip it.

## Consequences

- The path from controller to database can be followed by clicking through.
- One fewer dependency.
- Validation and audit are explicit calls, so one can be forgotten. An
  endpoint test covers rejected input for `POST /accounts`, and the FR-7.1
  integration test must cover every audited action.
- Services can grow too large. If one does, split it by operation.
