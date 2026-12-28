import { describe, expect, it } from "vitest";
import {
  panPoint,
  pointAtPixel,
  pixelAtPoint,
  project,
  selectPoint,
  storedBusinessPoint,
  tehran,
  unproject,
  visibleTiles,
} from "./map-model";

describe("business location geometry", () => {
  it("round-trips an actual regional point and rounds a selection to six decimals", () => {
    const point = { lat: 35.68922345, lng: 51.38901654 };
    const roundTrip = unproject(project(point, 13), 13);
    expect(roundTrip.lat).toBeCloseTo(point.lat, 9);
    expect(roundTrip.lng).toBeCloseTo(point.lng, 9);
    expect(selectPoint(point)).toEqual({ lat: 35.689223, lng: 51.389017 });
    expect(selectPoint({ lat: 100, lng: 0 })).toBeNull();
    expect(storedBusinessPoint(null, null)).toBeNull();
    expect(storedBusinessPoint("35", 51)).toBeNull();
  });
  it("maps viewport center and a click to WGS84 and pans without changing zoom", () => {
    const size = { x: 320, y: 240 };
    expect(pixelAtPoint(tehran, 13, size, tehran)).toEqual({ x: 160, y: 120 });
    expect(pointAtPixel(tehran, 13, size, { x: 160, y: 120 }).lat).toBeCloseTo(
      tehran.lat,
      9,
    );
    expect(panPoint(tehran, 13, 96, 0).lng).toBeGreaterThan(tehran.lng);
    expect(
      pointAtPixel(tehran, 13, size, { x: 240, y: 30 }).lng,
    ).toBeGreaterThan(tehran.lng);
  });
  it("requests only a bounded visible grid of standard OSM raster tiles", () => {
    const tiles = visibleTiles(tehran, 13, { x: 320, y: 240 });
    expect(tiles.length).toBeLessThan(9);
    expect(tiles.length).toBeGreaterThan(0);
    expect(
      tiles.every((tile) =>
        /^https:\/\/tile\.openstreetmap\.org\/13\/\d+\/\d+\.png$/.test(
          tile.url,
        ),
      ),
    ).toBe(true);
    expect(visibleTiles(tehran, 13, { x: 100_000, y: 240 })).toEqual([]);
  });
});
