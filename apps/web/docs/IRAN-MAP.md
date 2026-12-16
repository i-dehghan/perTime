# PerTime Iran map (Step 15)

The shared RTL `IranMap` component replaces the illustrative map on customer
business details and supports optional business coordinates in provider setup and
provider edit. Every business in the sample directory has a **synthetic** point in
the Tehran area. A marker is not a verified business address. Registration remains
an in-memory preview, not production persistence. Selecting a point updates the
local form draft; pressing the existing save button commits it to the preview
state for the next navigation. The address text stays independently editable.
The picker does not request device location or reverse-geocode addresses.
The region check is an approximate bounding rectangle, not national borders.

The map stays closed until a person explicitly opens it. The default preview uses
only the currently visible OpenStreetMap raster tiles over HTTPS with attribution,
ordinary browser caching and a valid referer. Do not prefetch or store tiles for
offline use. Map controls, city presets, errors and coordinate labels are Persian.
Raster labels are the map provider's local labels; **not every label is guaranteed
Persian**. OSM's public tile server is best-effort, not a production SLA; use an
approved map provider for commercial production. On network failure, the address
and coordinates remain visible and manual coordinates work without a map.

## Optional Neshan Persian map

The official `@neshan-maps-platform/maplibre-sdk` 6.16.0 adapter supports the
provider's RTL vector labels, controls and attribution. It is intentionally loaded
from local vendor assets only, not a remote executable CDN script. Map SDK access,
WebGL2, Internet and a valid domain-restricted public Web Map key are required.

1. Obtain a public **Web Map** key from https://platform.neshan.org/. Restrict it to
   the permitted local/deployment origins. Do not use a private services API key.
2. From the repository root, install the pinned SDK in the ignored tooling folder:

   ```sh
   npm install --prefix .tooling/neshan-sdk --ignore-scripts --save-exact @neshan-maps-platform/maplibre-sdk@6.16.0
   node apps/web/scripts/prepare-neshan.mjs
   ```

   On Windows use `npm.cmd` instead of `npm`.
3. Copy `apps/web/public/maps/config.example.json` to
   `apps/web/public/maps/local-config.json` and enter the public Web Map key in the
   `webKey` field. The local configuration and vendor folder are Git-ignored.
   Never commit credentials or request a private key from users. A public browser
   key is visible to browsers by design, so enforce provider-side origin and quota
   restrictions. Provision local config/vendor assets separately for deployment.
4. Rebuild Angular and open a business details page. Click **نمایش نقشه ایران**.
   Confirm Neshan shows Persian labels, retains provider branding/attribution, and
   supports pan, zoom and selecting coordinates in provider setup/edit. If the
   SDK, key or network is unavailable, the component displays the fallback and an
   explanatory message. Automated tests use controlled substitutes for external
   services; a successful real-service test still requires an authorized key.

No new Angular packages or lockfile changes are required by the fallback. The SDK
install and actual Neshan/OSM service access were not executed in the packaging
environment. Review provider terms, quotas and data/privacy requirements before
production. Reverse geocoding and authoritative service validation belong to a
later integration stage; no backend service key is embedded in the frontend.

References:
- https://www.npmjs.com/package/@neshan-maps-platform/maplibre-sdk (6.16.0)
- https://operations.osmfoundation.org/policies/tiles/
- https://www.openstreetmap.org/copyright
