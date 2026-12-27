# PerTime semantic actions — Angular (Stage 48Q)

The original provider Figma exports 03.033-14/15/16/17 supply the RTL catalog,
service and schedule structure. The owner's later request permits stronger
visual hierarchy without crowding the screen. Keep the brand navy, teal,
Vazirmatn and existing admin dark dashboard. No changes to the underlying
product or the approved source artwork.

Use the same global semantic system in `apps/web/src/features/shared/_action-system.scss`:
- `data-pt-action="primary"`: save, create, send; dark teal, white text.
- `data-pt-action="edit"`: edit/change; blue tint, pencil icon.
- `data-pt-action="positive"`: activate/accept; green tint, check icon.
- `data-pt-action="danger"`: deactivate/reject/cancel a record; coral tint,
  minus-circle icon. This does not imply deletion.
- `data-pt-action="neutral"`: dismiss an unsaved form, retry, details; grey.
- `data-pt-status="active|inactive|pending|accepted|granted|rejected|cancelled|revoked|..."`:
  informational badges, not interactive commands. Text and dot are retained
  independently of color. Unknown states use neutral styling.

Dark admin uses matching semantic hues adapted for contrast, not a light-theme
override of the dashboard. Preserve existing labels, authorization, disabled
conditions and API handlers. Navigation, calendar/time-slot tiles, checkboxes,
filters and tab selectors are not commands and retain their distinct selection
treatment. Newly added commands should opt into these variants rather than
invent a new color. Shared minimum action target is 44px.

Provider service cards show server-derived counts, active/inactive badge,
category and interval, plus a two-column command grid. Search is local display
filter only. ScrollNumberPicker and PersianTimePicker use the same native
scrollable list and accessible modal, with draft confirmation/cancellation and
Persian display. The entire numeric field opens the list; there is no separate direct input.
The list remains keyboard accessible; valid
ranges are 1–3650 days, 5–240 minutes, and exact 24×60 local wall-clock choices.
The backend validates the same ranges and canonical HH:mm.
