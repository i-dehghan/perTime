// Coordinates are WGS84. The extent is an approximate regional rectangle,
// not a test of political boundaries, addresses or service availability.
export type GeoPoint = Readonly<{ lat: number; lng: number }>;
export type Pixel = Readonly<{ x: number; y: number }>;
export const iranExtent = { south: 24, west: 43.5, north: 40.5, east: 64 } as const;
export const tehran: GeoPoint = { lat: 35.6892, lng: 51.3890 };
export const iranOverview: GeoPoint = { lat: 32.4, lng: 53.8 };
export const cityPresets = [
  { name: 'تهران', point: tehran },
  { name: 'مشهد', point: { lat: 36.2972, lng: 59.6067 } },
  { name: 'اصفهان', point: { lat: 32.6546, lng: 51.6680 } },
  { name: 'شیراز', point: { lat: 29.5918, lng: 52.5837 } },
  { name: 'تبریز', point: { lat: 38.0962, lng: 46.2738 } },
  { name: 'اهواز', point: { lat: 31.3183, lng: 48.6706 } },
  { name: 'رشت', point: { lat: 37.2808, lng: 49.5832 } },
  { name: 'بندرعباس', point: { lat: 27.1832, lng: 56.2666 } },
] as const;
export const tileSize = 256;
export const minZoom = 4;
export const maxZoom = 18;
const mercatorLimit = 85.05112878;
const clamp = (n: number, min: number, max: number) => Math.min(max, Math.max(min, n));
export const mapZoom = (value: number) => clamp(Number.isFinite(value) ? Math.round(value) : 12, minZoom, maxZoom);
export function regionalPoint(point: GeoPoint): boolean {
  return Number.isFinite(point.lat) && Number.isFinite(point.lng) &&
    point.lat >= iranExtent.south && point.lat <= iranExtent.north &&
    point.lng >= iranExtent.west && point.lng <= iranExtent.east;
}
export function parseCoordinate(value: string): number | null {
  const normalized = value.trim().replace(/[۰-۹]/g, c => String(c.charCodeAt(0) - 0x6f0))
    .replace(/[٠-٩]/g, c => String(c.charCodeAt(0) - 0x660)).replace(/٫/g, '.');
  if (!/^-?\d+(?:\.\d+)?$/.test(normalized)) return null;
  const result = Number(normalized);
  return Number.isFinite(result) ? result : null;
}
export function readPoint(latText: string, lngText: string): GeoPoint | null {
  const lat = parseCoordinate(latText), lng = parseCoordinate(lngText);
  if (lat === null || lng === null || !regionalPoint({ lat, lng })) return null;
  return { lat: Math.round(lat * 1e6) / 1e6, lng: Math.round(lng * 1e6) / 1e6 };
}
export function regionalCenter(point: GeoPoint): GeoPoint {
  if (!Number.isFinite(point.lat) || !Number.isFinite(point.lng)) return tehran;
  return { lat: clamp(point.lat, iranExtent.south, iranExtent.north), lng: clamp(point.lng, iranExtent.west, iranExtent.east) };
}
export function project(point: GeoPoint, zoom: number): Pixel {
  const scale = tileSize * 2 ** mapZoom(zoom);
  const sine = Math.sin(clamp(point.lat, -mercatorLimit, mercatorLimit) * Math.PI / 180);
  return { x: (point.lng + 180) / 360 * scale, y: (0.5 - Math.log((1 + sine) / (1 - sine)) / (4 * Math.PI)) * scale };
}
export function unproject(pixel: Pixel, zoom: number): GeoPoint {
  const scale = tileSize * 2 ** mapZoom(zoom);
  return { lat: Math.atan(Math.sinh(Math.PI * (1 - 2 * pixel.y / scale))) * 180 / Math.PI, lng: pixel.x / scale * 360 - 180 };
}
export function panPoint(center: GeoPoint, zoom: number, dx: number, dy: number): GeoPoint {
  const p = project(center, zoom);
  return regionalCenter(unproject({ x: p.x + dx, y: p.y + dy }, zoom));
}
export function pointAtPixel(center: GeoPoint, zoom: number, size: Pixel, pixel: Pixel): GeoPoint {
  const p = project(center, zoom);
  return unproject({ x: p.x - size.x / 2 + pixel.x, y: p.y - size.y / 2 + pixel.y }, zoom);
}
export function pixelAtPoint(center: GeoPoint, zoom: number, size: Pixel, point: GeoPoint): Pixel {
  const c = project(center, zoom), p = project(point, zoom);
  return { x: p.x - c.x + size.x / 2, y: p.y - c.y + size.y / 2 };
}
export type MapTile = Readonly<{ key: string; url: string; x: number; y: number }>;
export function visibleTiles(center: GeoPoint, zoom: number, size: Pixel): MapTile[] {
  if (!regionalPoint(center) || !Number.isFinite(size.x) || !Number.isFinite(size.y) || size.x <= 0 || size.y <= 0 || size.x > 1600 || size.y > 1000) return [];
  const z = mapZoom(zoom), p = project(center, z), count = 2 ** z;
  const left = p.x - size.x / 2, top = p.y - size.y / 2;
  const firstX = Math.floor(left / tileSize), lastX = Math.ceil((left + size.x) / tileSize) - 1;
  const firstY = Math.floor(top / tileSize), lastY = Math.ceil((top + size.y) / tileSize) - 1;
  const tiles: MapTile[] = [];
  for (let y = Math.max(0, firstY); y <= Math.min(count - 1, lastY); y++) {
    for (let x = Math.max(0, firstX); x <= Math.min(count - 1, lastX); x++) {
      tiles.push({ key: `${z}/${x}/${y}`, url: `https://tile.openstreetmap.org/${z}/${x}/${y}.png`, x: x * tileSize - left, y: y * tileSize - top });
    }
  }
  return tiles;
}
export function osmLocationUrl(point: GeoPoint, zoom = 15): string {
  return `https://www.openstreetmap.org/?mlat=${point.lat.toFixed(6)}&mlon=${point.lng.toFixed(6)}#map=${mapZoom(zoom)}/${point.lat.toFixed(6)}/${point.lng.toFixed(6)}`;
}
export function configuredNeshanKey(value: unknown): string | null {
  if (!value || typeof value !== 'object') return null;
  const config = value as Record<string, unknown>;
  const key = typeof config['webKey'] === 'string' ? config['webKey'].trim() : '';
  // Only the browser-facing, domain-restricted key belongs in this file.
  return config['provider'] === 'neshan' && key.length >= 8 && key.length <= 256 && /^[A-Za-z0-9._-]+$/.test(key) && !/YOUR|EXAMPLE|PLACEHOLDER/i.test(key) ? key : null;
}

// Accept an actual saved business position only; missing/invalid coordinates
// must not silently put the customer-facing business marker in Tehran.
export function storedBusinessPoint(latitude: unknown, longitude: unknown): GeoPoint | null {
  if (typeof latitude !== 'number' || typeof longitude !== 'number') return null;
  const point = { lat: latitude, lng: longitude };
  return regionalPoint(point) ? point : null;
}
