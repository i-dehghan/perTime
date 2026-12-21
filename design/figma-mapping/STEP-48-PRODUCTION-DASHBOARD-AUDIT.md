# Stage 48A — Production dashboard alignment

Figma read-only comparison on 2026-12-21; no design changes.

| Reference | Production integration | Remaining |
|---|---|---|
| Customer dashboard, 2149:4838 | Exact Figma ring and weekday marker SVG assets stored locally; real current Tehran date, weekly due totals, service count and today filter; rounded real service rows, search and real category data | Full frame-by-frame visual signoff, exact licensed Dana font, provider profiles/photos and all variants |
| Provider dashboard, 2065:6421 | Exact teal ring asset and markers, real weekly due count and unique customer count, today filter, rounded customer rows and brand header | Exact service-specific statistic presentation, complete Figma icon and font matching |
| Admin dark reference, 4928:53271 | Community overview screenshot confirmed dark navy, violet/cyan accents, sidebar and grouped reporting widgets. Existing RTL implementation with actual data kept, no redesign | Individual reference frames and full pixel-level review |

The mobile ring asset geometry is derived from Figma export (334.001 × 330.709), markers (8 × 8). Device OS status and home bars are not simulated. Real product does not use mock names, photos, metrics or a direct chat feature. Existing approved six-digit OTP differs intentionally from the older four-slot reference.

Verification: production-shaped Chromium over HTTPS with disposable PostgreSQL and synthetic account sessions at 390px and 320px, checked loaded original asset images, ring and page width, today toggle and real category selection. Admin tested 1440px and 390px. This is a focused visual alignment pass, not pixel-perfect acceptance for every Figma frame.
