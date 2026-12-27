# PerTime post-review — central administration design

The prior owner-approved reference is Free Dark Admin Dashboards (Figma
54:3148, sidebar 54:3149, dashboard 54:3150). The established Stage 30 assets
and Stage 48 audit are the source for this refresh: navy background, soft
violet/cyan reporting accent, right-side RTL navigation, local icon exports,
PerTime mark and Vazirmatn. No new Figma assets or pixel-perfect review are
claimed and the source design is not modified.

* Grouped searchable navigation retains all 14 admin routes; active path is
  indicated visually and by `aria-current`. Mobile navigation is an explicit
  disclosure; logout remains visible. Sidebar scrolls independently on desktop.
* Metric cards contain only API-returned totals. The seven-day activity
  line/area chart uses real day-by-day counts, a zero baseline, integer grid
  ticks, Jalali dates and an accessible expandable table of values. Separate
  weekly visit/booking totals are derived from that same series, replacing the
  previous decorative 100% business progress bar.
* Booking status ring and legend use actual totals, explicit status colors and
  neutral remainder/empty treatment. Recent requests and city breakdown keep the
  backend projections and show meaningful empty states.
* Administrative list/card surfaces align fields and command controls at 44px,
  distinguish search-empty from no records, and keep table scroll local.
  Shared semantic action styles handle save, edit, decline, logout and neutral
  commands (existing dark variants); forms preserve all handlers and validation.
* Loading skeleton is shown before the first successful result without
  flashing fabricated zeros. Retry and logout retain the existing auth/data
  lifecycle. No backend, storage, dependency or secret changes.

Frontend navigation grouping and dashboard plot derivation are pure model
functions, separate from API/state orchestration and HTML/SCSS presentation.
Browser evidence uses only synthetic mock data locally; hosted actual
PostgreSQL browser regression is extended for disclosure, active/search
nav and chart details. Real release CI remains the integration verification.
