# ADR-0010: Microsoft's OpenAPI generator, rendered with Swagger UI

## Status

Accepted

## Context

ADR-0008 makes the API the only "see it work" surface, and promises an
interactive Swagger UI at `/swagger`. That needs two separate pieces:

1. A **generator** that turns endpoint metadata (routes, verbs, parameter
   and response types, collected by ASP.NET Core's ApiExplorer) into an
   OpenAPI document.
2. A **UI** that renders that document as a page a reviewer can click
   through and send requests from.

Before .NET 9, the `webapi` template shipped Swashbuckle, a third-party
package that did both. From .NET 9 the template ships
`Microsoft.AspNetCore.OpenApi` instead, which does the generation only;
Microsoft deliberately provides no UI. The Phase 0 skeleton came from the
.NET 10 template, so it generated `/openapi/v1.json` but had nothing at
`/swagger`, contradicting ADR-0008.

## Decision

- **Generation:** `Microsoft.AspNetCore.OpenApi` (`AddOpenApi()` /
  `MapOpenApi()`), as the template set it up. Document at
  `/openapi/v1.json`, OpenAPI 3.1.
- **UI:** `Swashbuckle.AspNetCore.SwaggerUI`, the UI-only package from
  Swashbuckle, pointed at `/openapi/v1.json`. Served at `/swagger`.
- **Exposure:** both are mapped only in the Development environment.
  `docker-compose.yml` sets `ASPNETCORE_ENVIRONMENT=Development`, so the
  one-command local run still exposes them. A deployed (Production)
  instance does not.

## Alternatives considered

- **Scalar (`Scalar.AspNetCore`).** A modern UI that Microsoft's docs show
  alongside the new generator. Rejected on recognizability: every .NET
  reviewer knows Swagger UI on sight, fewer know Scalar, and it would
  have meant changing the `/swagger` path promised in ADR-0008 and the
  inventory. It is a drop-in swap later, because it reads the same
  document.
- **Full Swashbuckle (`Swashbuckle.AspNetCore`, generator + UI).** The
  pre-.NET 9 default. Rejected because it replaces Microsoft's generator
  with a second one: two sources of truth for the document, and moving
  away from where the platform is now heading, for no gain.
- **No UI; document plus Postman/Bruno collection only.** Rejected
  because ADR-0008 makes the "try it without reading the code" surface a
  Core deliverable, and a reviewer shouldn't need to install a tool to
  get it. The committed collection is still planned, in addition to the UI.
- **Expose the docs in every environment.** Rejected. Listing every route
  and schema on a deployed banking API hands an attacker a map, and
  nothing about the reviewer experience requires it.

## Consequences

- One generator, one document. Swagger UI, Postman and Bruno all consume
  the same `/openapi/v1.json`.
- The document is only as good as the endpoint metadata. Each controller
  must declare its response codes (`[ProducesResponseType]`), or the
  document shows only a `200`. Once auth lands (Phase 2) a document
  transformer must describe the JWT bearer scheme so Swagger UI can send
  authenticated requests.
- The compose container now runs as Development, which also loads
  `appsettings.Development.json` (verbose EF Core SQL logging). That suits
  a local demo environment; the cloud deployment sets its own environment.
- `tests/Ledgerline.Tests/ApiDocs/ApiDocsTests.cs` checks both halves of
  the exposure rule: served in Development, `404` in Production.
