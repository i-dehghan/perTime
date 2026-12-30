# Laravel/React QR camera reliability

Verified source: `707de06877b26bf74dd3bed55e36a327a208dc2f`
(tree `85c3b7b0e5fc38bf58bef43c841cdb22b39bee6a`), Laravel/React integration branch.

The standard perspective-aware ZXing decoder sometimes rejects valid clean,
aligned code patterns. A reproducible matrix of 240 invitation codes and
240 check-in codes, generated with the production QR renderer's 280 px,
2-module margin and M correction settings, produced 14 and 15 ordinary
decoder failures respectively. The checksum-validated pure QR path decoded
all 29 rejected frames. Combined decoding recovered all 480 exact fixture
payloads, and an empty frame remained rejected.

`RelationshipQrReader` preserves the primary perspective-aware decoder and
tries one pure QR decode of the same captured bitmap only for retryable ZXing
NotFound, Format or Checksum errors. The original hints and error are
restored after the retry. This is not a bypass for purpose, membership,
expiry, consent, ownership, or replay verification. No backend endpoint,
database, native camera capture, automatic submission or authorization rule
changed. The existing pinned ZXing library 0.23.0 is now declared directly
instead of relying on its transitive peer installation; no package version
changed.

Verification against the actual code:

- React: 35 tests / 11 files passed, including 480 deterministic fixture
  frames across both purposes and a negative empty-frame case.
- TypeScript, combined Vite build and separate customer, provider and admin
  panel builds passed.
- PHP 8.4.29 isolated SQLite migration/seed and real API health passed.
- Existing unchanged Chromium virtual-camera E2E passed both check-in and
  invitation flows using actual issued QR pixels rendered into Y4M camera
  frames: no write on scan, explicit submission and independent membership
  consent, stopped camera tracks, success receipt and replay denial.
- No production data, live SMS, external providers or real payments used.
  The virtual camera is not a substitute for physical Android/iPhone camera
  testing under real lighting, angle, focus and permission conditions.
