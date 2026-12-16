# Step 15 — Iran map / location selection

Base: `42af03b7fd4c6520b73e715112f8f9bcae2b8ae7`, branch `feature/phase-zero-integration`.
The owner requested a real Persian Iran map rather than the illustration in the
new customer design. The customer business detail group in `end user.svg` was
inspected again: it shows an address and compact rounded map with a central pin.
The provider export is lower resolution; the existing setup/edit forms are
extended with an optional location picker, not asserted to be pixel-exact.

| Design / requirement | Step 15 change | Remaining |
| --- | --- | --- |
| Customer address map | Compact inactive card, real online map when opened, marker per sample business, zoom and pan | Live-service/visual confirmation, real addresses |
| Persian Iran map | Persian controls and city presets; optional official Neshan RTL vector SDK | Authorized Web Map key and provider label/style verification; default OSM labels are not fully guaranteed Persian |
| Provider setup/edit | Same map component, click or center selection, manual coordinate input, saved in the session draft | Full province/city list, actual geocoding, production persistence |
| Offline/error | Visible unavailable message and manual coordinate/address access | No offline tiles; authorized offline provider would be separate scope |
| Privacy | No device location request; explicit activation; no map prefetch or secret service key | Production provider terms, origin restrictions and privacy review |

Decisions: open map on demand to avoid unnecessary network requests; use compact
132px inactive and 240px active map region to preserve layout while offering an
interactive viewport. Raster map is a no-key preview fallback, not an SLA-backed
production service. Neshan SDK is optional and installed from its pinned official
package locally; no dependency lockfile change and no remote executable CDN in
app runtime. The historical illustration is not displayed. No Figma modifications.
All coordinates are explicitly synthetic or manually selected; the rectangular
extent is not proof of being within national boundaries. No new backend scope.

Validation: nine edited source/test baseline blobs match the remote. 38/38
model/source checks passed in both default and Tehran TZ. Pure model and DOM
adapter strict TypeScript, seven TS syntax checks and Python harness syntax passed.
Full Angular template compilation and 162 expected browser checks are pending.
Four new browser scenarios use local mocks, not live third-party map traffic.
Real Neshan and OSM access not executed here. See `apps/web/docs/IRAN-MAP.md`.
Dana family and weights were previously verified in Figma; no authorized font
binary is present in the inspected design exports. Font application remains open.
