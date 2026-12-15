# Step 14 — Customer business directory and dashboard

Base: `e6b4bb85981288f6f822d16ba3f0ab0e2e31d74e`, branch `feature/phase-zero-integration`.
Latest design references supplied by the owner: `end user.svg` (14094 × 6670) and `Provider.webp` (2048 × 688). The customer business and home groups were inspected; the previous export inventory remains historical. This stage does not edit the Figma file.

| Design group | Implementation | Remaining |
| --- | --- | --- |
| Customer business grid | Responsive two-column business cards, independent IDs, normalized search, category chips, rating, bookmark and empty states | Exact pixel comparison; final real category/business data and cover art |
| Saved businesses | Shared session-local business IDs, list and detail synchronization | API persistence and account ownership |
| Business detail | Cover/avatar, rating, service-specific navigation, seven-day opening hours with Tehran open/closed state, local review aggregation and example service history | Actual business information, genuine address/geocoding, exact visual comparison |
| Map | Original map illustration extracted from owner SVG, visibly labeled sample; no geolocation/API calls | Real map/location integration |
| Home | Shared business-scoped visits, Jalali dates, current Persian week, date/status filters, contextual action sheet, preview unread marker | Full request lifecycle and booking design variants |
| Navigation | Customer-only SVG icon approximations and active indicator | Exact official vector paths and Dana font |

Images: three cover photos and the map illustration were extracted from embedded raster assets in `end user.svg`, resized and encoded as WebP. No full screen screenshots are used as controls. The automotive fixture has no approved automotive photo in the new design export, so those cards use a neutral icon placeholder. The sample catalog remains the two existing active categories; six explicitly synthetic businesses use stable IDs and catalog-linked services. Bookmarks, ratings, visits and reviews remain browser-memory previews. Opening status is derived from sample hours, not real availability; reservation time slots remain synthetic. Chat has only a minimal seeded unread message for this stage; media and full conversation semantics remain open. No map provider, fonts, dependencies, API, backend or database migration added.

Validation in packaging environment: all 30 model/source checks passed (Node 22.16, also with TZ=Asia/Tehran). Pure business model passed strict TypeScript; 12 changed/new TypeScript files passed syntax transpilation; Python browser harness syntax and WebP files verified. Angular build and browser execution pending: no local checkout or installed Angular dependencies and direct Git/DNS unavailable. Four additional browser scenarios bring the expected audit total from 154 to 158; they are not yet executed.

Next: run Angular production build and complete browser acceptance; then implement Step 15 (Jalali wheel/quick dates, complete booking and request states). Other new design groups remain open before Backend development.
