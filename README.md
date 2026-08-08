# Daraja QA Framework

A self-contained sandbox that mimics the request/callback flow of Safaricom's
**M-Pesa Daraja API** (STK Push / Lipa na M-Pesa Online), built specifically
as a **QA and test-automation showcase**. It pairs a small ASP.NET Core API
that behaves like the Daraja STK Push + callback contract with a full,
multi-layer automated test suite (integration, UI, manual/exploratory, and
load) exercising it.

The point isn't the payments logic — it's demonstrating how to test an
asynchronous, callback-driven, at-least-once-delivery API correctly:
authentication on both the request and callback paths, idempotent handling of
duplicate callbacks, and traceability from requirement to test case.

## How it's organized

```
DarajaQAFramework.slnx
├── src/
│   └── DarajaSandbox.Api/              ASP.NET Core 10 Web API (the system under test)
├── tests/
│   ├── DarajaSandbox.Api.IntegrationTests/   xUnit + Testcontainers (real SQL Server)
│   ├── DarajaSandbox.UI.PlaywrightTests/     Playwright browser tests (scaffolded)
│   ├── DarajaSandbox.Api.PostmanCollection/  Manual/exploratory + CI smoke via Newman
│   └── DarajaSandbox.LoadTests/              k6 concurrency/idempotency load test
└── docs/
    ├── test-plan.md                    Scope, tooling, entry/exit criteria
    └── traceability-matrix.md          Requirement → test case mapping
```

## The API project (`src/DarajaSandbox.Api`)

An ASP.NET Core Web API (.NET 10) that stands in for Safaricom's Daraja
sandbox so the test suite has something realistic — but local and
controllable — to run against. It models the STK Push flow end to end:

| Endpoint | Purpose |
|---|---|
| `POST /stkpush/initiate` | Client requests an STK push; requires `X-Api-Key` header. Creates a `Pending` transaction and returns a `CheckoutRequestId`. |
| `POST /stkpush/callback/{storeId}` | Simulates Safaricom's async callback to your system once the customer completes/cancels the prompt. Requires `X-Callback-Secret` header. Resolves the transaction to `Success`/`Failed`. |
| `GET /stkpush/status/{checkoutRequestId}` | Poll the current state of a transaction. |

Key behaviors worth knowing when reading or extending the code:

- **Two separate auth checks** — `X-Api-Key` is checked in
  `StkPushController.Initiate` itself; `X-Callback-Secret` is enforced by
  `SignatureValidationMiddleware` for any request under `/stkpush/callback/*`.
  They're intentionally independent so a regression in one doesn't silently
  mask the other.
- **Callback idempotency** — M-Pesa is documented to redeliver callbacks, so
  the callback handler only processes a transaction if it hasn't already
  reached `Success`. Concurrent duplicate deliveries must still leave the
  transaction in exactly one terminal state.
- **EF Core + SQL Server**, with migrations applied automatically on startup
  (`app.Database.Migrate()` in `Program.cs`) — fine for a sandbox, not a
  pattern to copy into production.
- **Serilog** request logging to console and rolling daily files under
  `Logs/`.
- In `Development`, Scalar's OpenAPI UI is available at `/scalar` (root `/`
  redirects there).

## What the tests are for

Each layer targets a different kind of risk in this API, and the mapping
from requirement → test case → automated test lives in
[`docs/traceability-matrix.md`](docs/traceability-matrix.md) (see
[`docs/test-plan.md`](docs/test-plan.md) for the full scope/entry/exit
criteria).

| Layer | Tool | Location | What it proves |
|---|---|---|---|
| Integration | xUnit + FluentAssertions + `WebApplicationFactory` + Testcontainers | `tests/DarajaSandbox.Api.IntegrationTests/` | Full request/response contract against a **real** SQL Server instance spun up in Docker per test run — auth on both endpoints, idempotency under concurrent duplicate callbacks, storeId mismatch handling. |
| UI (browser) | Playwright | `tests/DarajaSandbox.UI.PlaywrightTests/` | Scaffolded for future browser-driven scenarios against a hosted checkout UI, if one is added. Currently no test cases. |
| Manual / exploratory / CI smoke | Postman collection + Newman | `tests/DarajaSandbox.Api.PostmanCollection/` | Human-runnable requests mirroring the automated test cases; also run headlessly via `newman` in CI as an HTML-reported smoke check. |
| Load / concurrency | k6 | `tests/DarajaSandbox.LoadTests/idempotency_load.js` | Fires many concurrent duplicate callback deliveries at a pre-seeded transaction and asserts the system still lands on exactly one `Success` — the same idempotency guarantee as TC-003, under real concurrency. |

The core test cases (`TC-001`–`TC-005`, implemented in
`StkPushTests.cs`) cover:

1. Valid `initiate` request → `200` + `CheckoutRequestId`.
2. `initiate` without `X-Api-Key` → `401`.
3. Five concurrent duplicate callbacks for the same transaction → exactly one
   `Success` recorded.
4. Callback with a `storeId` that doesn't match the transaction → `400`.
5. Callback without `X-Callback-Secret` → `401`.

## Tech stack

- **.NET 10 / ASP.NET Core Web API** — the sandbox itself
- **Entity Framework Core 10** (SQL Server provider) — persistence + migrations
- **Serilog** — structured logging (console + rolling file sinks)
- **Scalar** — OpenAPI reference UI in Development
- **xUnit + FluentAssertions** — integration test framework/assertions
- **Testcontainers (.NET)** — ephemeral, real SQL Server container per test run
- **Playwright (.NET)** — browser/UI automation (scaffolded)
- **Postman + Newman** (with `newman-reporter-htmlextra`) — manual/exploratory + CI smoke testing
- **k6** — load/concurrency testing (JavaScript)
- **GitHub Actions** — CI (`.github/workflows/ci.yml`)

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server instance for running the API standalone — either:
  - **LocalDB** (Windows, ships with Visual Studio / SQL Server Express tools), or
  - any reachable SQL Server (local, Docker, or remote)
- **Docker Desktop** running — required by the integration tests (Testcontainers
  spins up `mcr.microsoft.com/mssql/server:2022-latest`)
- [Node.js](https://nodejs.org/) + `npm install -g newman newman-reporter-htmlextra` — only if you want to run the Postman collection via CLI
- [k6](https://k6.io/docs/get-started/installation/) — only if you want to run the load test
- Playwright browsers — only if running the UI test project (see below)

## Setting up the database connection string

The API reads its connection string from configuration key
`ConnectionStrings:Default`. The default in
`src/DarajaSandbox.Api/appsettings.json` targets LocalDB:

```json
{
  "ConnectionStrings": {
    "Default": "Server=(localdb)\\MSSQLLocalDB;Database=DarajaSandbox;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Sandbox": {
    "SharedSecret": "daraja-sandbox-secret-2026",
    "BusinessShortCode": "174379"
  }
}
```

To point at a different SQL Server (e.g. a Docker container or remote
instance), override it — don't edit the committed file with real
credentials. Use one of:

**`appsettings.Development.json` / `appsettings.Local.json`** (git-ignored,
create if needed):

```json
{
  "ConnectionStrings": {
    "Default": "Server=localhost,1433;Database=DarajaSandbox;User Id=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
  }
}
```

**User secrets** (recommended for local dev with credentials):

```bash
cd src/DarajaSandbox.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=DarajaSandbox;User Id=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
```

**Environment variable** (double underscore separates nested keys):

```bash
# bash/zsh
export ConnectionStrings__Default="Server=localhost,1433;Database=DarajaSandbox;User Id=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
```

```powershell
# PowerShell
$env:ConnectionStrings__Default = "Server=localhost,1433;Database=DarajaSandbox;User Id=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
```

The database and schema are created automatically on startup via
`Database.Migrate()` — no manual `dotnet ef database update` step is needed
for normal use. The integration tests never touch this connection string at
all; they spin up and migrate their own disposable SQL Server container via
Testcontainers.

If you also change `Sandbox:SharedSecret`, update it consistently across
`appsettings.json`, the Postman environment
(`tests/DarajaSandbox.Api.PostmanCollection/sandbox.postman_environment.json`),
and any k6 (`CALLBACK_SECRET`) or manual invocations — requests and
callbacks are rejected on mismatch.

## Running the API

```bash
cd src/DarajaSandbox.Api
dotnet restore
dotnet run
```

By default this listens on the ports configured in `Properties/launchSettings.json`.
In `Development`, browse to `/scalar` for an interactive OpenAPI reference
(the root `/` redirects there automatically).

## Running the tests

**Everything** (from the repo root, via the solution file):

```bash
dotnet restore DarajaQAFramework.slnx
dotnet build DarajaQAFramework.slnx --configuration Release
dotnet test DarajaQAFramework.slnx --configuration Release
```

**Integration tests only** (requires Docker running):

```bash
dotnet test tests/DarajaSandbox.Api.IntegrationTests/DarajaSandbox.Api.IntegrationTests.csproj
```

**UI (Playwright) tests** — install browsers once after building, then run:

```bash
dotnet build tests/DarajaSandbox.UI.PlaywrightTests
pwsh tests/DarajaSandbox.UI.PlaywrightTests/bin/Debug/net10.0/playwright.ps1 install --with-deps
dotnet test tests/DarajaSandbox.UI.PlaywrightTests/DarajaSandbox.UI.PlaywrightTests.csproj
```

**Postman collection** (API must be running locally first):

```bash
npm install -g newman newman-reporter-htmlextra
newman run tests/DarajaSandbox.Api.PostmanCollection/DarajaSandbox.postman_collection.json \
  -e tests/DarajaSandbox.Api.PostmanCollection/sandbox.postman_environment.json \
  --reporters cli,htmlextra --reporter-htmlextra-export newman-report.html
```

Or import the collection + environment directly into the Postman app for
manual/exploratory testing.

**Load test** (API must be running locally first; seed a transaction via
the Postman collection's "STK Push - Initiate" request to get a
`StoreId`/`CheckoutRequestId` pair):

```bash
k6 run tests/DarajaSandbox.LoadTests/idempotency_load.js \
  -e BASE_URL=http://localhost:5000 \
  -e STORE_ID=STORE-001 \
  -e CHECKOUT_ID=<id-from-initiate>
```

## Continuous Integration

`.github/workflows/ci.yml` runs on push/PR to `main`: restores and builds
the solution, runs the integration test suite (Docker is available on
GitHub-hosted runners for Testcontainers), runs the Postman collection via
Newman, installs Playwright browsers and runs the UI tests, and uploads all
`.trx`/HTML results as build artifacts.
