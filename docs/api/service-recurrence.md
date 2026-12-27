# Service recurrence and visit timing

Recurrence is independent of the appointment duration. For backward compatibility the
service API retains the field name `intervalDays`; when a `recurrenceUnit` is supplied,
this field is the count in that unit, not a conversion to days.

| Field | Accepted values |
|---|---|
| `recurrenceUnit` | `hour`, `day`, `month`, `year`; legacy rows default to `day` |
| `intervalDays` | integer 1–3650 hours/days, 1–120 months, or 1–10 years |
| `durationMinutes` | independently 5–240 minutes, `null`/default business slot; edit with 0 to clear |

Calendar recurrence adds whole Persian-calendar months or years with calendar end-of-month
clamping. It never assumes a fixed day length for a month or year. Hourly recurrence adds
elapsed hours to a valid Tehran local visit time. Hourly visit writes require
`visitTime` (HH:mm:ss, minute precision); the server resolves it to UTC and rejects future
visits. Same-day due dates are allowed only for a valid hourly time snapshot.
Calendar-day visits preserve the prior date-only contract.

Each visit stores a snapshot of the count and unit, plus precise UTC instants for hourly
visits. Editing service cadence does not mutate prior visits or due times. Older visits
without snapshots retain the original date difference. Existing reminder/override date
controls still operate on calendar days; on hourly visits they preserve the hour of the
computed due instant. Appointment reminders are separate from recurring-visit reminders.

The PostgreSQL additive migration creates these fields and keeps existing visits and
services. Local SQLite uses additive service/visit settings tables. All service changes
remain owner-scoped. No live SMS is sent by these changes.
