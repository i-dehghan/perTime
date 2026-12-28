# PerTime Laravel activity catalog and historical ownership

Reference: .NET/Angular exact `0d6fc3906a767bb9bf7bb4898843bc666e167c77`,
`ProviderBusinesses.CategoryAsync`, `SetServiceActiveAsync`,
`EditServiceAsync` and `preview-setup.html`. One current category per
business; historical service categories are distinct. Not a simultaneous
multi-activity offering model.

## Transition and service lifecycle

- `GET /api/v1/operations/provider/businesses/{id}/service-catalog` returns
  all owned service definitions with their immutable `categoryId`, including
  inactive history. `GET .../services` returns active offered services in the
  business's current active category only.
- `POST .../services/{serviceId}/active` changes the state explicitly. Activation
  is allowed only for a service in the current active category. Deactivation
  never deletes appointments, visit snapshots, or consent records.
- `POST .../category {categoryId}` requires a business owner and an active target
  category. A 409 means another category still has active services; retire
  them first. Business and service writes serialize on the same business row.
  Provider profile and admin business write routes apply the same guard.
- New service names are unique in `(business_id, category_id, name)`. The same
  label may exist in a different historical activity as a different service ID.
  Edits require an offered service. Renaming a service with booking history is
  denied (409); create a separate definition instead. Fields retain category
  and service identity; edits for retired services are denied.
- Customer booking options/availability/create, capacity watches, new visits
  and recurring reminders require an offered service. A previously booked
  pending/accepted appointment retains its occupancy and may be approved,
  rejected or cancelled even after the category changes. Rescheduling retired
  services returns 409. Booking history includes `serviceOffered` and original
  `categoryId`; visit history returns `categoryId` alongside the preserved
  field snapshots. Appointment reminders for existing accepted bookings remain
  eligible despite retiring the service if all original consent and preference
  conditions remain valid.

## Migration and validation

`2026_12_28_000400_service_category_history` adds the required category FK,
backfills the only category persisted in each existing business, and replaces
name uniqueness with activity-scoped uniqueness. Existing service IDs and all
old fields/history/booking/consent rows remain unchanged. No invented category
is inferred for a pre-upgrade business previously reclassified by old clients;
historical snapshots remain untouched. Destructive rollback is deliberately
blocked. No import from the original .NET schema.

Disposable old SQLite migration verified original row/column snapshots for
14 businesses, 28 services, 84 visits, 42 bookings, 6 field definitions and 6
versions, 56 relationships and 42 consent events; foreign_key_check clean,
non-null/category FK verified and repeated migration no-op. To reproduce,
install locked dependencies in both checkouts and run:

```sh
PERTIME_ACTIVITY_MIGRATION=1 python3 tests/activity-upgrade.py /path/to/old/apps/backend-laravel
```

An independently populated previous-version PostgreSQL database was also upgraded: historical row digests for services, visits, bookings, relationships and business data were unchanged, original category backfill was non-null and both service foreign keys were verified. The real PostgreSQL integration test includes simultaneous creation of an old
category service and activity change: only one operation can win; no active
service can remain off-category. The focused PHP test covers provider and admin
bypass denial, owner scope, immutable old visit/field snapshots, old appointment
accept/cancel, blocked reschedule/new booking, occupancy preservation and safe
reactivation. The real Chromium activity test exercises selected/current cards,
explicit old-service state changes, saved transition, Persian single-field
scroll picker, earlier historical service action denial and 320/400px layout.
