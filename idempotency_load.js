// k6 run tests/DarajaSandbox.LoadTests/idempotency_load.js
import http from 'k6/http';
import { check, sleep } from 'k6';

export const options = {
    vus: 50,           // 50 concurrent virtual users
    duration: '30s',
    thresholds: {
        http_req_failed: ['rate<0.01'],  // <1% errors
        http_req_duration: ['p(95)<500'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';
const SECRET = __ENV.CALLBACK_SECRET || 'daraja-sandbox-secret-2026';

// One shared checkoutRequestId — all 50 VUs hammer the same callback
const CHECKOUT_ID = __ENV.CHECKOUT_ID || 'idempotency-test-001';

export default function () {
    const payload = JSON.stringify({
        checkoutRequestId: CHECKOUT_ID,
        resultCode: 0,
        resultDesc: 'The service request is processed successfully.',
        storeId: 'STORE-LOAD',
    });

    const res = http.post(`${BASE_URL}/stkpush/callback/STORE-LOAD`, payload, {
        headers: {
            'Content-Type': 'application/json',
            'X-Callback-Secret': SECRET,
        },
    });

    check(res, {
        'status is 200': (r) => r.status === 200,
    });

    sleep(0.1);
}