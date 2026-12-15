# Step 13 — Frontend acceptance

The preview remains synthetic, not a production client. The 63 original reference exports are inventoried in STEP-11-AUDIT.md and the gallery. Their proposed routes are not visual approval. No admin Figma frames or licensed Dana files were available in the supplied export.

## Automated checks (owner checkout)

1. `node --experimental-strip-types --test apps/web/tests/preview-models.test.mjs` from repository root.
2. `cd apps/web && npm run build` (production build required; ng serve does not test the installed worker).
3. Optional browser tooling, in a separate Python environment with Playwright and Chromium installed: `python apps/web/tests/frontend-browser-audit.py --chromium /usr/bin/chromium` from the repository root. Omit --chromium when Playwright-managed Chromium is installed. No change to Angular dependencies. Output includes route screenshots and JSON results; failures exit nonzero. Browser run checks routes at 320, 400 and 1280 pixels, RTL, overflow, modal dismissal/focus, calendar navigation and controlled offline reload. Installation as an OS app is not automated.
4. Review the report and compare screenshots to the 63 exports, including state variants, at the equivalent logical viewport; route screenshots alone do not prove design fidelity.
5. Manually install PWA on supported browser and reopen offline after first online load; verify missing optional art is graceful. Verify keyboard navigation, focus, contrast and long labels. Check all forms, empty/error states, and mobile safe areas.

## Outstanding gates

- Licensed Dana font and approved admin mockups are required for design sign-off. Do not copy fonts without license or assume the provisional admin design is approved.
- DesignPreview now delegates to six standalone feature groups; independent route-level lazy loading and finer decomposition are future optimization.
- Browser and production build checks require actual execution. Do not mark visual comparisons or PWA installation passed on the strength of model tests.
- All identity, business data, booking, payments and notifications are preview-only. API contracts and authorization are backend work; no preview data may be treated as verified account data.
