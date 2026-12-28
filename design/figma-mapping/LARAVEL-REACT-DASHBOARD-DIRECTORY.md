# React visual parity — customer dashboard, directory and admin dashboard

Compared Laravel/React baseline `816b891e8e2f5556aed4c44e9ee2af5aa9cc7ecd`
with exact .NET/Angular reference `0d6fc3906a767bb9bf7bb4898843bc666e167c77`.
The original `end user.pdf` and `Provider.pdf` were rendered locally for the
reference canvases. Customer crops `03.033-45.png` (home) and `03.033-46.png`
(directory), the approved shared weekly ring and markers, connected Angular
customer pages, and the admin panel template/style/projection were inspected.
Admin is not in the supplied PDFs; the authoritative dark direction is the
separately approved admin Community reference documented in Stage 48A.

| Screen | Before | Implemented alignment |
| --- | --- | --- |
| Customer home | CSS approximated circle, arbitrary total/all future date shown as week; raw generic recurring and recent rows | Exact authorized coral ring and marker assets; real Tehran date, active future recurrence and Saturday–Friday range, service count, today/search/filter, business photo or neutral avatar, compact actionable rounded rows; recent booking block with semantic statuses and real date range, no empty pagination |
| Directory | Ungrouped colored cards and generic list skeletons; no reminder toggle | Member-first explicit section headings, photo/neutral gradient 176:209 covers, category pills and city, per-member bookmark and reminder buttons with accessible state, card skeletons and preserved cursor paging/button fallback; permission boundaries unchanged |
| Admin | Generic metrics/bar graph, omitted city distribution and recent date | Dark navy card hierarchy, linked KPI cards, truthful seven-day line chart and accessible data table, period totals, status donut (neutral remainder), actual city distribution, date/status in recent table, refresh, loading/error/empty states, responsive overflow confined to table region |

Tests: strict TypeScript/Vite build; 26 React unit tests (5 new model test cases
covering integer chart/zero baseline, neutral status remainder, exact-time
recurrence, local week and Persian filtering). Actual Chromium authenticated
with disposable synthetic local SQLite customer and admin accounts; captured
320/390/1280 px for home, directory, and admin. Checked no horizontal viewport
overflow, no page JS errors, real API-derived metric/chart values and recent
booking count, member-first section ordering, no non-member photo access,
bookmark/mute state roundtrip, search empty state, ring image loaded and today
filter. All browser requests were limited to loopback; no production data or
external SMS/map/push calls. The realtime socket is not tested by this focused
visual script; the previous integrated role/realtime checks are separate.

Intentional differences: user-approved Vazirmatn rather than original Dana; no
simulated OS status bars, stock Figma product imagery, ratings, fabricated
customer data, or direct messaging. Recent booking is a post-Figma requirement
and precedes the ring as on the connected Angular implementation. Non-member
photos are deliberately not exposed; booking/membership and mute controls
are real product operations below the cover. Admin's sidebar grouping/search,
remaining customer/provider screens, all visual states, physical device tests
and pixel-level measurement remain outside this focused slice. No backend
migration or API policy change; exact visual sign-off remains a product-owner
acceptance gate.
