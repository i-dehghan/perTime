# Business profile photo and location

The provider's profile editor displays one square, cropped thumbnail above
the business name. The stored image remains a normalized JPEG without metadata;
the visual crop does not destroy pixels. Tap the image to access the native
JPEG/PNG picker, replace the image, or confirm removal. The image is uploaded
or removed immediately; other profile fields and location use the existing
profile save command. New businesses must first save their profile before
uploading an image.

## Removal
- PostgreSQL: `DELETE /api/v1/operations/provider/businesses/{id}/photo`
  with a verified provider session and the existing HTTPS
  `X-PerTime-Identity: 1` write guard.
- Isolated SQLite: `DELETE /api/v1/workspace/provider/businesses/{id}/photo`
  with the existing role session, loopback and `X-PerTime-Workspace: 1` guard.
- Only the current owner can remove the scoped row, returning 204 even when
  their photo is already absent. Foreign or unavailable businesses return
  404; wrong-role and invalid write requests are denied by existing guards.
- The owner and consented customer's next read returns 404; profile and
  directory photo-presence flags become false. Previous photos are not kept
  as historical attachments. No database migration or changes to consent,
  user identity, service, booking or billing records.

## Location
The provider edit and setup screens have no latitude/longitude text inputs.
Open the existing OSM map, pan/zoom, tap a location or choose the map center.
The marker and nonnumeric selection status reflect the draft; the existing
profile save persists the same validated WGS84 pair. Clearing the selection
and saving removes the optional position. No device geolocation is requested,
and raster tiles remain opt-in with attribution (no new map provider).
