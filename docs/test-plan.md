# Test Plan — Daraja Sandbox API

## 1. Objective

Verify that the `DarajaSandbox.Api` STK push sandbox behaves correctly and
safely under the M-Pesa Daraja callback model: request initiation, signed
callback delivery, idempotent processing of duplicate callbacks, and status
lookup.

## 2. Scope

In scope:

- `POST /stkpush/initiate`
- `POST /stkpush/callback/{storeId}`
- `GET /stkpush/status/{checkoutRequestId}`
- Request authentication (`X-Api-Key`) and callback authentication
  (`X-Callback-Secret`, enforced by `SignatureValidationMiddleware`)
- Callback idempotency (a transaction must resolve to exactly one terminal
  state even if M-Pesa redelivers the callback)

Out of scope:

- Real Safaricom Daraja sandbox/production integration (this project is a
  local stand-in for it)
- Load/performance SLAs beyond the idempotency-under-concurrency check

## 3. Test Levels & Tooling

| Level | Tool | Location |
|---|---|---|
| Integration (API, real DB via Testcontainers) | xUnit + FluentAssertions + `WebApplicationFactory` | `tests/DarajaSandbox.Api.IntegrationTests/` |
| UI (end-to-end, browser) | Playwright | `tests/DarajaSandbox.UI.PlaywrightTests/` |
| Manual / exploratory / CI smoke | Postman collection | `tests/DarajaSandbox.Api.PostmanCollection/` |
| Load / concurrency | k6 | `tests/DarajaSandbox.LoadTests/idempotency_load.js` |

## 4. Test Environment

- API run locally (`dotnet run` — `src/DarajaSandbox.Api`) or under
  `WebApplicationFactory` for integration tests.
- SQL Server via Testcontainers (`mcr.microsoft.com/mssql/server:2022-latest`)
  for integration tests; local SQL Server (see `appsettings.json`) for manual
  runs.
- Shared secrets (`Sandbox:SharedSecret`) must match between the API config
  and whatever client (Postman, k6, integration tests) is exercising it.

## 5. Entry Criteria

- API builds and starts without error.
- `Sandbox:SharedSecret` and `Sandbox:BusinessShortCode` configured.
- Docker available (integration tests spin up a SQL Server container).

## 6. Exit Criteria

- All integration test cases in section 7 pass in CI.
- No open Critical/High severity defects against in-scope endpoints.

## 7. Test Cases

See `docs/traceability-matrix.md` for the full requirement → test case
mapping. Case IDs (`TC-001`..`TC-005`) are implemented in
`StkPushTests.cs` and mirrored as requests in the Postman collection.

## 8. Risks

- Duplicate/out-of-order callback delivery is the primary risk this sandbox
  models (M-Pesa is documented to retry callbacks) — covered by TC-003 and
  `idempotency_load.js`.
- `SignatureValidationMiddleware` only guards the `/stkpush/callback/*`
  path; the `/stkpush/initiate` key check lives separately in the
  controller — both are exercised independently (TC-002, TC-005) so a
  regression in either one is caught.
