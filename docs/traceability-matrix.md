# Traceability Matrix — Daraja Sandbox API

| Req ID | Requirement | Test Case | Automated In | Postman Request |
|---|---|---|---|---|
| REQ-01 | `POST /stkpush/initiate` with a valid `X-Api-Key` returns 200 and a `CheckoutRequestId` | TC-001 | `StkPushTests.Initiate_ValidRequest_Returns200WithCheckoutRequestId` | STK Push - Initiate |
| REQ-02 | `POST /stkpush/initiate` without `X-Api-Key` returns 401 | TC-002 | `StkPushTests.Initiate_MissingApiKey_Returns401` | STK Push - Initiate (missing API key -> 401) |
| REQ-03 | Duplicate callback deliveries for the same `CheckoutRequestId` result in exactly one `Success` record (idempotency guard) | TC-003 | `StkPushTests.Callback_DuplicateDelivery_ProcessedOnlyOnce` | STK Push - Callback (success) + STK Push - Status |
| REQ-04 | A callback whose route `storeId` does not match the transaction's `StoreId` is rejected with 400 | TC-004 | `StkPushTests.Callback_WrongStoreId_ReturnsBadRequest` | — |
| REQ-05 | A callback without `X-Callback-Secret` returns 401 (`SignatureValidationMiddleware`) | TC-005 | `StkPushTests.Callback_MissingSecret_Returns401` | STK Push - Callback (missing secret -> 401) |
| REQ-06 | `GET /stkpush/status/{checkoutRequestId}` reflects the current transaction state | Covered indirectly via TC-003's assertion | `StkPushTests.Callback_DuplicateDelivery_ProcessedOnlyOnce` | STK Push - Status |
| REQ-07 | The system stays correct under concurrent duplicate callback delivery (load) | Load scenario | `idempotency_load.js` | — |

## Notes

- REQ-06 has no dedicated positive/negative test case yet (e.g. unknown
  `checkoutRequestId` → 404 is implemented in `StkPushController.Status` but
  not currently asserted by an automated test). Tracked as a gap.
- `DarajaSandbox.UI.PlaywrightTests` currently has no test cases — reserved
  for future browser-driven scenarios against a hosted sandbox UI, if one is
  added.
  
# Traceability Matrix — Daraja QA Framework

| Req ID | Requirement | Test Case ID | Automated Test | Layer |
|--------|-------------|--------------|----------------|-------|
| REQ-01 | STK Push initiation returns CheckoutRequestId | TC-001 | `Initiate_ValidRequest_Returns200` | Integration |
| REQ-02 | Unauthorized initiation rejected | TC-002 | `Initiate_MissingApiKey_Returns401` | Integration |
| REQ-03 | Duplicate callbacks are idempotent | TC-003 | `Callback_DuplicateDelivery_ProcessedOnlyOnce` | Integration + k6 |
| REQ-04 | Callback for wrong StoreId rejected | TC-004 | `Callback_WrongStoreId_ReturnsBadRequest` | Integration |
| REQ-05 | Callback without secret header rejected | TC-005 | `Callback_MissingSecret_Returns401` | Integration |
| REQ-06 | Checkout UI shows success after callback | TC-006 | `CheckoutPage_ShowsSuccess` | Playwright |
| REQ-07 | 50 concurrent callbacks maintain DB consistency | TC-007 | k6 `idempotency_load.js` | Load |
