# Third-party design attribution

## Administration dashboard

The PerTime administration panel adapts the **Free Dark Admin Dashboards** Figma Community resource attributed to Malik Ali ([@malik_ali](https://www.figma.com/@malik_ali)):

- Community source: https://www.figma.com/community/file/1325597018063319916/free-dark-admin-dashboards
- The reference also incorporates the Dashdark X visual design associated with [BRIX Templates](https://brixtemplates.com/templates/devlink-dark-mode-dashboard-webflow-template/).
- Figma's [Community copyright and licensing guidance](https://help.figma.com/hc/en-us/articles/360042296374-Figma-Community-copyright-and-licensing) states that free Community files use [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The original listing was not directly accessible at the time this notice was prepared; confirm its file-specific terms before external redistribution.

PerTime adapts the design for Iranian Persian RTL, Angular, PerTime branding, dynamic charts, actual administrative workflows and responsive layouts. The eleven SVGs in `apps/web/public/admin-icons/` were obtained from the supplied Community design copy; the full reference screenshot and template data are not distributed. This notice does not change the license of PerTime or assert a license for other third-party assets.

Attribution corroboration: [Uinkits resource listing](https://www.uinkits.com/blog-post/best-figma-templates-for-ui-ux-designers) and [ThemeWagon's DashdarkX credit](https://themewagon.com/themes/dashdarkx/).

## QR check-in dependencies
The web application uses qrcode (MIT) for client-side QR encoding and
@zxing/browser (MIT), with its @zxing/library peer (Apache-2.0), for local
camera decoding. Package versions and dependency license identifiers are
recorded in the npm lockfile; preserve the distributed upstream license
notices when packaging the application.


## Business image normalization
The API uses SkiaSharp 4.159.0 (MIT) and its matching Linux NoDependencies
native runtime assets. Exact packages are pinned in both backend lockfiles.
The upstream native third-party notices and MIT license are included in each
compiled product publish under `licenses/`. See the official package:
https://www.nuget.org/packages/SkiaSharp/4.159.0.


## Persian typography
The owner approved Vazirmatn as PerTime's standard Persian typeface on
2026-12-21. The product self-hosts the pinned Vazirmatn 33.0.3 variable font
(SIL Open Font License 1.1); the original notice is packaged at
`fonts/vazirmatn/OFL.txt`. Source: https://github.com/rastikerdar/vazirmatn.
The optional private licensed-font tooling is not enabled by default and no
commercial IranSans font binary is included or required.

## Local acceptance SQLite
The owner requested temporary local SQLite startup on 2026-12-21. The
local-workspace-only reference uses SQLitePCLRaw.bundle_e_sqlite3 3.0.5
and the native SQLite 3.53.4 public-domain package, replacing the vulnerable
SQLitePCLRaw.lib.e_sqlite3 2.1.11 dependency. Verified the actual loaded
SQLite version and local build without warnings. Production Release contains
neither SQLite nor its local authentication host.
