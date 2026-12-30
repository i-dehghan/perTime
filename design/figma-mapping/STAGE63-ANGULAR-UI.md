# Stage 63 — Angular navigation and inbox UX refinement

The approved customer/provider source remains the owner-supplied Provider.pdf
and end user.pdf (canvas 1:8); the prior PDF audit and reference crops in
`apps/web/public/figma-reference` were reviewed. Admin retains the prior
approved dark dashboard styling (54:3148/3149/3150) and all actual routes.
Live Figma was not modified; this is a targeted usability/states pass rather
than a claim of pixel-perfect comparison of every source frame.

- Existing 14-route grouped administration menu enhanced with Persian/Arabic
  keyboard normalization, page/title/route and capability-group search,
  live result count, explicit clear, Enter-to-first-result focus, mobile
  disclosure focus and escape, and capability breadcrumb. Closing the mobile
  menu clears its query so reopening never hides unrelated pages. Existing table
  filtering uses the same normalization; no backend queries or privileges change.
- Both customer/provider inboxes retain existing mobile page header, rounded
  notification cards and consent-authorized realtime, and distinguish first
  loading, unavailable/retry, empty inbox, and all-read filtered inbox.
  A visible reset action returns from the all-read filter. Initial service
  failure no longer masquerades as a loaded empty response; successful
  realtime refresh clears a stale error. No private information is introduced.
- Native links and buttons retain their labels and visible focus; mobile
  at 320px uses a single column for the menu and 44px clear target. Existing
  colors, Vazirmatn, dark admin, calendar, logo, role tabs and page flows remain.
- The dedicated browser runner `apps/web/tests/stage63-ui-browser.py` requires
  a disposable loopback HTTPS local SQLite host and the already-approved local
  test-only administrator credentials via environment variables. No actual
  SMS/payment/push, real customers, physical camera or device installation.

## Local evidence

- Actual Angular combined production build and all three independent panel
  builds completed; reran the combined and customer builds after the final
  source refinements. Only the existing unused RouterLink/CommonJS warnings.
- Configured Node model/architecture suites 87/87 both UTC and Asia/Tehran;
  added normalized Persian variant, business group, token and route searches.
- Actual HTTPS isolated SQLite Chromium acceptance against the compiled
  stage-62 backend and final combined Angular output: admin at 1280/390/320 px,
  customer and provider at 390/320 px; live server responses, scoped login,
  clear/search/count, group results, Enter focus, mobile Esc/reopen, real retry
  after controlled local request failure, no horizontal overflow or page JS
  errors. First browser attempt found a stale search when reopening the mobile
  menu; fixed and reran successfully. Ten actual screenshots captured; the
  320px focused search, mobile dashboard, and both inboxes were inspected.
- Full PDF-canvas rasterization was attempted but could not be completed promptly
  in this executor; prior verified frame mappings and retained component
  assets were inspected. No all-frame or physical-device signoff is claimed.
