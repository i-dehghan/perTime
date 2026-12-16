// Runtime adapter for the optional, locally prepared official Neshan SDK.
// No remote executable script URLs, service keys or geolocation requests.
export type MapLngLat = { lng: number; lat: number };
export interface NeshanMap {
  on(name: 'load' | 'error' | 'moveend' | 'click', handler: (event: { lngLat?: MapLngLat }) => void): NeshanMap;
  getCenter(): MapLngLat;
  getZoom(): number;
  jumpTo(options: { center?: [number, number]; zoom?: number }): NeshanMap;
  resize(): NeshanMap;
  remove(): void;
}
interface NeshanMarker {
  setLngLat(point: [number, number]): NeshanMarker;
  addTo(map: NeshanMap): NeshanMarker;
  remove(): void;
}
export interface NeshanSdk {
  Map: new (options: {
    container: HTMLElement; style: string; center: [number, number]; zoom: number;
    apiKey: string; minZoom: number; maxZoom: number; maxBounds: [[number, number], [number, number]];
    logoPosition: 'bottom-left'; copyRightPosition: 'bottom-right';
    cooperativeGestures: boolean;
  }) => NeshanMap;
  Marker: new (options: { color: string }) => NeshanMarker;
}
export type { NeshanMarker };
const vendorRoot = 'maps/vendor/';
let loading: Promise<NeshanSdk> | undefined;
function globalSdk(): NeshanSdk | undefined {
  return (window as Window & { maplibregl?: NeshanSdk }).maplibregl;
}
function loadElement(element: HTMLScriptElement | HTMLLinkElement): Promise<void> {
  return new Promise((resolve, reject) => {
    const timer = window.setTimeout(() => finish(false), 12000);
    function finish(ok: boolean) {
      window.clearTimeout(timer);
      element.onload = null;
      element.onerror = null;
      if (ok) resolve();
      else { element.remove(); reject(new Error('Map SDK asset unavailable')); }
    }
    element.onload = () => finish(true);
    element.onerror = () => finish(false);
    document.head.appendChild(element);
  });
}
export function loadNeshanSdk(): Promise<NeshanSdk> {
  if (!loading) {
    loading = (async () => {
      const css = document.createElement('link');
      css.rel = 'stylesheet'; css.href = vendorRoot + 'neshan-maplibre-sdk.css';
      const js = document.createElement('script');
      js.src = vendorRoot + 'neshan-maplibre-sdk.umd.js'; js.async = true;
      try {
        await loadElement(css);
        if (!globalSdk()) await loadElement(js);
        const sdk = globalSdk();
        if (!sdk || typeof sdk.Map !== 'function' || typeof sdk.Marker !== 'function') throw new Error('Unsupported map SDK');
        return sdk;
      } catch (error) {
        css.remove(); js.remove(); throw error;
      }
    })().catch(error => { loading = undefined; throw error; });
  }
  return loading;
}
