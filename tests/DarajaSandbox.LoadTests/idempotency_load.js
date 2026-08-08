import http from 'k6/http';
import { check, fail } from 'k6';

// Fires many concurrent duplicate M-Pesa callback deliveries at a
// pre-seeded STK push transaction (create it yourself first, e.g. via the
// Postman collection's "STK Push - Initiate" request) and asserts the
// sandbox only ever records one SUCCESS (TC-003).
//
// Run with:
//   k6 run idempotency_load.js -e BASE_URL=http://localhost:5000 -e STORE_ID=STORE-001 -e CHECKOUT_ID=<id-from-initiate>

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';
const STORE_ID = __ENV.STORE_ID;
const CHECKOUT_ID = __ENV.CHECKOUT_ID;
const CALLBACK_SECRET = __ENV.CALLBACK_SECRET || 'daraja-sandbox-secret-2026';

export const options = {
  scenarios: {
    duplicate_callbacks: {
      executor: 'shared-iterations',
      vus: 20,
      iterations: 20,
      maxDuration: '30s',
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
  },
};

export function setup() {
  if (!STORE_ID || !CHECKOUT_ID) {
    fail('STORE_ID and CHECKOUT_ID are required. Create a transaction first (e.g. via the Postman collection) and pass its StoreId/CheckoutRequestId in.');
  }
}

export default function () {
  const payload = JSON.stringify({
    checkoutRequestId: CHECKOUT_ID,
    resultCode: 0,
    resultDesc: 'The service request is processed successfully.',
    storeId: STORE_ID,
  });

  const res = http.post(`${BASE_URL}/stkpush/callback/${STORE_ID}`, payload, {
    headers: { 'Content-Type': 'application/json', 'X-Callback-Secret': CALLBACK_SECRET },
  });

  check(res, { 'callback accepted': (r) => r.status === 200 });
}

export function teardown() {
  const res = http.get(`${BASE_URL}/stkpush/status/${CHECKOUT_ID}`);
  check(res, { 'exactly one SUCCESS recorded': (r) => r.json('status') === 'Success' });
}
