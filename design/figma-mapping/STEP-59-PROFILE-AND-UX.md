# Stage 59 — Provider profile and common operational UX

References: owner-supplied Provider.pdf / end user.pdf and the existing
offline frame `03.033-28.png` (provider edit). The owner's new square
avatar and map-only input requirements intentionally override the original
profile frame. The main customer/provider PDF-derived navigation, home,
calendar and brand assets remain; admin keeps the approved dark reference.

- Provider setup/edit: square 112px photo with an edit indicator above the
  selected business name; bottom sheet with native picker, replace, delete
  confirmation and cancel. Hidden file input, separate status feedback and
  disabled upload until the business exists. Location only on the opt-in map;
  no raw coordinate inputs or numeric location summary in the provider form.
  Edit save does not send an existing business into setup/category onboarding.
- Shared operational UI: consistent light and dark semantic surfaces,
  form spacing, page header, meaningful success/error/loading/empty states,
  responsive pagination and support message hierarchy. Applies to support,
  subscriptions and SMS wallet, including embedded admin pages.
- Customer/provider: improved bottom navigation contrast and active marker,
  compact readable unread-notification cards, semantic booking/consent
  actions and feedback. Existing booking slots, QR, calendar, RTL, font,
  consent and provider workflow behavior are retained.
- Administration: dark visual identity retained; desktop horizontal table
  track keeps the first column visible, narrow screen table scroll remains.
- Real browser checks cover role screens at 320px and 400px, including
  additional setup/edit, check-in, relationships, wallet, subscription
  and support routes. Initial full local browser suite reached the new
  profile interaction test; it exposed an intermittent timing issue
  after route navigation. A fresh targeted run passed the feature
  including map-only selection/save/reload, native chooser,
  replace, cancel deletion, confirm deletion and persistence.
  Final test now waits for the actual square CSS dimensions before
  checking bounding boxes. No claims of pixel-perfect sign-off on every
  Figma variant or physical device.
