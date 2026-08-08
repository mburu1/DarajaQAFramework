# Manual API Test Walkthrough (Scalar + Postman)

Step-by-step notes for manually exercising the `DarajaSandbox.Api` STK Push
sandbox — once via the built-in Scalar UI, once via the Postman collection.
Both walk the same flow: **initiate → check status (Pending) → callback →
check status (Success)**.

## Correct base URL

The API listens on **`http://localhost:5274`** (from
`src/DarajaSandbox.Api/Properties/launchSettings.json`).

⚠️ The committed Postman environment
(`tests/DarajaSandbox.Api.PostmanCollection/sandbox.postman_environment.json`)
has `baseUrl` set to `http://localhost:5000`, which is **wrong** for this
project as it stands — fix it to `http://localhost:5274` (step-by-step
below) before running anything, or requests will just fail to connect.

## Shared values (from `appsettings.json`)

| Key | Value |
|---|---|
| `X-Api-Key` (initiate) | `daraja-sandbox-secret-2026` |
| `X-Callback-Secret` (callback) | `daraja-sandbox-secret-2026` |
| `storeId` | `STORE-001` (or any string, just stay consistent across the 3 calls) |
| `businessShortCode` | `174379` |

## 0. Start the API first

```bash
cd src/DarajaSandbox.Api
dotnet run
```

Wait for `Now listening on: http://localhost:5274` in the console before
testing.

---

## A. Testing via Scalar (browser UI)

1. Open **`http://localhost:5274/scalar`** in the browser (root `/` also
   redirects here in Development).
2. In the left sidebar, expand **StkPush** to see the three operations:
   `POST /stkpush/initiate`, `POST /stkpush/callback/{storeId}`,
   `GET /stkpush/status/{checkoutRequestId}`.

### A1. Initiate a push

1. Click **`/stkpush/initiate`** → **Test Request**.
2. Under **Headers**, add a new row: key `X-Api-Key`, value
   `daraja-sandbox-secret-2026`.
3. In **Request Body**, replace the JSON with:
   ```json
   {
     "storeId": "STORE-001",
     "phoneNumber": "254700000001",
     "amount": 100,
     "businessShortCode": "174379"
   }
   ```
4. Click **Send**.
5. Expect **`200 OK`** with a body like:
   ```json
   { "checkoutRequestId": "<some-guid>", "message": "STK Push initiated successfully." }
   ```
6. **Copy the `checkoutRequestId`** — you need it for the next steps.

### A2. Check status (should be Pending)

1. Click **`/stkpush/status/{checkoutRequestId}`** → **Test Request**.
2. Under **Variables**, set `checkoutRequestId` to the value copied above.
3. Click **Send**.
4. Expect **`200 OK`**, `"status": "Pending"`.

### A3. Send the callback

1. Click **`/stkpush/callback/{storeId}`** → **Test Request**.
2. Under **Variables**, set `storeId` to `STORE-001`.
3. Under **Headers**, add a new row: key `X-Callback-Secret`, value
   `daraja-sandbox-secret-2026`.
4. In **Request Body**, replace the JSON with:
   ```json
   {
     "checkoutRequestId": "<paste the id from A1>",
     "resultCode": 0,
     "resultDesc": "The service request is processed successfully.",
     "storeId": "STORE-001"
   }
   ```
5. Click **Send**.
6. Expect **`200 OK`**, `{ "message": "Callback processed." }`.

### A4. Check status again (should be Success)

1. Go back to **`/stkpush/status/{checkoutRequestId}`**.
2. `checkoutRequestId` variable should still be filled in — click **Send**
   again.
3. Expect **`200 OK`**, `"status": "Success"`.

### A5. Negative cases worth trying

- **A1** without the `X-Api-Key` header → expect `401`.
- **A3** without the `X-Callback-Secret` header → expect `401`.
- **A3** with a `storeId` in the URL that doesn't match the transaction's
  original `storeId` → expect `400`.
- **A3** sent twice (same `checkoutRequestId`) → second call should return
  `{ "message": "Already processed or unknown transaction." }` with `200`
  (idempotency guard), and status stays `Success`.

---

## B. Testing via Postman

### B1. Import

1. Open Postman → **Import** → select both:
   - `tests/DarajaSandbox.Api.PostmanCollection/DarajaSandbox.postman_collection.json`
   - `tests/DarajaSandbox.Api.PostmanCollection/sandbox.postman_environment.json`
2. Select the **"Daraja Sandbox - Local"** environment in the top-right
   environment dropdown.

### B2. Fix the base URL (one-time)

1. Click the environment dropdown → **Daraja Sandbox - Local** → edit (pencil
   icon).
2. Find the `baseUrl` variable — change its **Current Value** (and Initial
   Value, if you want it to persist) from `http://localhost:5000` to
   `http://localhost:5274`.
3. Save.

The other environment variables are already correct and don't need
changes: `apiKey` / `callbackSecret` = `daraja-sandbox-secret-2026`,
`storeId` = `STORE-001`, `checkoutRequestId` = empty (auto-filled by a test
script, see below).

### B3. Run the requests, in this order

The collection has 5 requests. Run them top to bottom the first time:

1. **STK Push - Initiate**
   Sends `X-Api-Key`, creates the transaction. Its test script asserts
   `200` + a non-empty `checkoutRequestId`, and **automatically saves it**
   into the `checkoutRequestId` environment variable — so you don't need to
   copy/paste anything for the next requests.

2. **STK Push - Initiate (missing API key -> 401)**
   Same body, no `X-Api-Key` header. Asserts `401`.

3. **STK Push - Callback (success)**
   Uses `{{checkoutRequestId}}` from step 1 automatically. Sends
   `X-Callback-Secret`. Asserts `200`.

4. **STK Push - Callback (missing secret -> 401)**
   Same idea without the secret header. Asserts `401`.

5. **STK Push - Status**
   `GET /stkpush/status/{{checkoutRequestId}}`. Asserts `200` and
   `status == "Success"` — this only passes if request 3 already ran and
   updated the same transaction.

Click **Send** on each request individually, or select the collection →
**Run** (Collection Runner) to execute all 5 in sequence — check the
"Test Results" tab after each to see the pass/fail assertions.

### B4. Alternative: run headlessly with Newman

```bash
npm install -g newman newman-reporter-htmlextra
newman run tests/DarajaSandbox.Api.PostmanCollection/DarajaSandbox.postman_collection.json \
  -e tests/DarajaSandbox.Api.PostmanCollection/sandbox.postman_environment.json \
  --reporters cli,htmlextra --reporter-htmlextra-export newman-report.html
```

This runs the same 5 requests in order and prints pass/fail per assertion
— note this still requires the `baseUrl` fix from B2 (edit the
`sandbox.postman_environment.json` file directly, or pass
`--env-var baseUrl=http://localhost:5274` to override it for the run
without touching the file).

---

## C. Load / idempotency testing via k6

`tests/DarajaSandbox.LoadTests/idempotency_load.js` fires 20 concurrent
duplicate callback deliveries at **one pre-seeded transaction** and asserts
the sandbox still lands on exactly one `Success` — this is TC-003 (see A5's
last bullet / B3 step 3) under real concurrency instead of just 5 sequential
duplicates.

### C1. Prerequisites

- [k6](https://k6.io/docs/get-started/installation/) installed
  (`k6 version` to check).
- The API running (`dotnet run` from `src/DarajaSandbox.Api`).
- **A fresh `Pending` transaction** — the callback only does anything
  useful the *first* time it flips a transaction to `Success`; running the
  load test against an already-`Success` transaction just exercises the
  "already processed" short-circuit, not the actual race. Get a new
  `checkoutRequestId` via Scalar (A1) or Postman ("STK Push - Initiate")
  each time before running k6.

### C2. Run it

```bash
k6 run tests/DarajaSandbox.LoadTests/idempotency_load.js \
  -e BASE_URL=http://localhost:5274 \
  -e STORE_ID=STORE-001 \
  -e CHECKOUT_ID=<checkoutRequestId from a fresh initiate call>
```

(`CALLBACK_SECRET` defaults to `daraja-sandbox-secret-2026`, matching
`appsettings.json`, so you don't need to pass it unless you changed the
secret.)

### C3. What to look for

- `http_req_failed` threshold (`rate<0.01`) should pass — near-zero HTTP
  failures across the 20 concurrent duplicate callbacks.
- The `teardown()` step re-checks `/stkpush/status/{CHECKOUT_ID}` and
  asserts `status == "Success"` exactly once — if the idempotency guard in
  `StkPushController.Callback` ever regresses (e.g. a race lets two
  concurrent requests both pass the `Status != Success` check before
  either writes), this is the check that would catch it.
- k6's summary table at the end shows checks passed/failed
  (`callback accepted`, `exactly one SUCCESS recorded`) — both should read
  `100%`.

---

## D. UI tests via Playwright — currently nothing to run

`tests/DarajaSandbox.UI.PlaywrightTests` has no test cases yet — it's
scaffolded (project references, `Microsoft.Playwright`/`Microsoft.Playwright.MSTest`
packages) but empty. `docs/traceability-matrix.md` tracks this as a known
gap (REQ-06 / TC-006, "Checkout UI shows success after callback", has no
automated coverage). There's no browser UI in this project yet for
Playwright to drive — that would need to exist first. Nothing to run here
until test cases and/or a UI are added.
