# Stage 48L — PDF-led mobile screen alignment

Owner supplied `Provider.pdf` and `end user.pdf` in commit
`c9a612e4fba8dd35d80da73a9c70309c064ca310`. Both are original full-canvas
Figma exports. Source canvas 1:8. The provider PDF is 22188 × 7448 pt and
the customer PDF 14094 × 6670 pt. Full canvases and individual 400px
screen crops were rendered for comparison; they are reference evidence, not
application images. No paid plan bypass or Figma writes. The live Figma
connector reached its Starter quota and the web file needs authentication.

| PDF design group | Actual route and presentation |
| --- | --- |
| Customer/provider login | Existing branded access design; approved six-slot OTP and direct sign-in retained |
| Customer home / provider customers | Full-width original brand header, ring first, actual service counts, primary CTA, rounded cards, search/filter, photo/neutral avatar, four role tabs; onboarding guide and operational controls below the focal content |
| Customer businesses | Two photo-led columns, search and horizontal category pills, original bookmark (PostgreSQL), discreet real reminder control, real data |
| Customer information | Full-bleed banner and overlapping avatar, inline information/appointment/booking navigation, actual offered services, schedule, address, preferences and historical snapshots |
| Customer add time / requests; provider requests | Quick date chips, real availability-based hour tiles and precise start/end choices; real status-tabbed booking cards with accept/reject/cancel/change |
| Provider category, services, hours, visits | Reference progress rail, outlined choices, compact service check/state rows, editable compact hours on SQLite and PostgreSQL, native form actions and historical field values |
| Customer/provider profile | Teal/navy full-width branded hero, real account name and masked mobile, rounded white sheet, compact icon menus, exit and real additional actions |
| Provider wallet | Current ledger balance, tariff, verified receipt and debit presentation; no fictional amounts |
| Provider scanner / QR | Dark scan viewport only uses camera when started, real manual-code fallback and short-lived QR |
| Notifications and relationships | Compact real notification rows and controls, current unread marker, consistent 400px panels. Central support stays distinct from direct conversation. |

Intentional differences: user-approved Vazirmatn rather than the original
font, six-digit rather than four-digit OTP, no emulated OS bars, no direct
customer-business chat or fabricated reviews, no reference portrait,
rating, map pin, wallet balance or other synthetic business content in the
production UI. Real consent, permissions, service history, dynamic fields,
overlap prevention and data remain authoritative. SQLite is the local
development subset; full payment, wallet and support require PostgreSQL.
Admin uses the separately approved dark dashboard and is not in these PDFs.

## Verification

- Actual compiled Chromium, synthetic local SQLite HTTPS source profile: both
  dashboards and profiles, directory/details, role navigation, provider pages,
  booking and appointments at 400 and 320 px; checked original assets, ring
  first-screen placement, no horizontal overflow, quick dates and authoritative
  availability tiles. Inspected full-page screenshots beside the PDF crops.
- Full local SQLite acceptance passed (including photo upload and actual two
  bookings, approval, consent, QR redemption/replay, compact schedule, catalog,
  admin and guide). Separate dev-server proxy browser run not attempted locally.
- PostgreSQL HTTPS regression and actual compiled desktop/mobile browsers
  passed for the dashboard, directory and saved business, provider
  profile/category/services/schedule and sandbox wallet/paid subscription.
- Angular build and 51/51 model tests in both UTC and Asia/Tehran; .NET
  build zero warnings/errors. Exact candidate GitHub Actions pending.

This is a material visual implementation and functional comparison, not a
claim that every design variant is pixel-identical. Direct chat/reviews,
physical camera and device status bars and unapproved mock data are excluded.
