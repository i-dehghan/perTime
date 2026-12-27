# Customer recent appointments

GET `/api/v1/operations/customer/bookings/recent?page=1` (PostgreSQL), or
`/api/v1/workspace/customer/bookings/recent?page=1` in the isolated Debug
SQLite acceptance environment. Requires authenticated customer role.

The server returns the seven Tehran calendar dates ending today, inclusive,
without using the browser/server machine's local timezone. All statuses
(pending, accepted, rejected, cancelled) are visible in the customer's own
consented booking history. Future dates beyond today and older dates do not
appear; existing data is not deleted. Page size 20, newest date/time then ID;
`hasMore` indicates another page. No supplied account or tenant ID is accepted.

```json
{"from":"2026-12-21","through":"2026-12-27","items":[{"id":"booking-id","businessId":"business-id","businessName":"نمونه","serviceName":"خدمت","date":"2026-12-26","start":"10:00:00","end":"10:30:00","status":"accepted"}],"hasMore":false}
```

The customer homepage renders this independently of recurring service due dates.
On WebSocket change/reconnect it refreshes the authorized read model.
