# Verified payment settlement foundation (Stage 43A)

No payment service has been selected or enabled. The provider-neutral core is
implemented and tested against a synthetic verifier; it cannot initiate an
external charge or mark a browser redirect as a paid receipt.

- Business owner's intent has unique business/request ID, server-selected gateway,
  purpose, immutable price in rial, and purchased subscription plan/duration
  snapshot; wallet amount must originate from an approved package/config, not
  untrusted origin. A trusted future provider initiation binds a unique authority.
- Server-to-server verifier must return exact stored gateway, authority and amount,
  normalized IRR currency, and unique verified reference. Null, mismatches and
  unconfirmed responses cannot credit or grant time. Original intent remains
  available for retry of verification, never initiating another charge.
- Settle under the business lock and single PostgreSQL transaction. Wallet
  settlement inserts a verified receipt plus exactly one append-only credit.
  Subscription settlement records exactly one purchased entitlement with the
  original plan snapshot and extensions after any current entitlement, without
  crediting the SMS wallet. The purchaser is recorded as initiating actor,
  with explicit verified intent reference (not an admin manual entitlement).
- Provider/admin read-only scoped payment history excludes the external
  authority and raw gateway data. Wallet and subscription UI reflect actual
  stored records. There is no public payment mutation or manual credit endpoint.

Next, owner must select the gateway and approve merchant integration/configuration
and price packages; implement the specific initiation/verification adapter with
signed/validated callback correlation and test using the provider sandbox/fake
transport. Live payment activation, merchant credentials and charges remain
separately approved. Never pass customer data or secrets to logs or source.
