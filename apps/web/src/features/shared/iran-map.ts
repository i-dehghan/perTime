import { AfterViewInit, Component, computed, ElementRef, EventEmitter, Input, OnDestroy, Output, signal, ViewChild } from '@angular/core';
import { cityPresets, configuredNeshanKey, iranExtent, iranOverview, mapZoom, maxZoom, minZoom, osmLocationUrl, panPoint, pixelAtPoint, pointAtPixel, readPoint, regionalCenter, regionalPoint, tehran, visibleTiles, type GeoPoint, type Pixel } from './iran-map-model';
import { loadNeshanSdk, type NeshanMap, type NeshanMarker, type NeshanSdk } from './neshan-map-loader';

type Mode = 'idle' | 'loading' | 'osm' | 'neshan' | 'offline';
@Component({ selector: 'pertime-iran-map', templateUrl: './iran-map.html', styleUrl: './iran-map.scss' })
export class IranMap implements AfterViewInit, OnDestroy {
  @Input() editable = false;
  @Input() set location(point: GeoPoint | null) {
    const next = point && regionalPoint(point) ? point : null;
    if (this.selection()?.lat === next?.lat && this.selection()?.lng === next?.lng) return;
    this.selection.set(next);
    this.syncFields(next);
    if (next) this.moveTo(next, 13);
    this.syncMarker();
  }
  @Output() readonly locationChange = new EventEmitter<GeoPoint | null>();
  @ViewChild('viewport', { static: true }) private viewport!: ElementRef<HTMLElement>;
  @ViewChild('neshanHost', { static: true }) private neshanHost!: ElementRef<HTMLElement>;
  readonly mode = signal<Mode>('idle');
  readonly message = signal('');
  readonly center = signal<GeoPoint>(tehran);
  readonly zoom = signal(13);
  readonly selection = signal<GeoPoint | null>(null);
  readonly size = signal<Pixel>({ x: 320, y: 240 });
  readonly tiles = computed(() => this.mode() === 'osm' ? visibleTiles(this.center(), this.zoom(), this.size()) : []);
  readonly pin = computed(() => { const p = this.selection(); return p ? pixelAtPoint(this.center(), this.zoom(), this.size(), p) : null; });
  readonly failedTiles = signal<ReadonlySet<string>>(new Set());
  readonly tileProblem = computed(() => this.tiles().some(tile => this.failedTiles().has(tile.key)));
  readonly cityPresets = cityPresets;
  readonly latitudeText = signal('');
  readonly longitudeText = signal('');
  readonly fieldError = signal('');
  readonly coordinateLabel = computed(() => {
    const p = this.selection();
    if (!p) return 'هنوز موقعیتی انتخاب نشده است.';
    const fmt = new Intl.NumberFormat('fa-IR', { minimumFractionDigits: 4, maximumFractionDigits: 6, useGrouping: false });
    return `عرض: ${fmt.format(p.lat)} · طول: ${fmt.format(p.lng)}`;
  });
  readonly externalUrl = computed(() => osmLocationUrl(this.selection() ?? this.center(), this.zoom()));
  readonly minZoom = minZoom;
  readonly maxZoom = maxZoom;
  private resizeObserver?: ResizeObserver;
  private sdk?: NeshanSdk;
  private map?: NeshanMap;
  private marker?: NeshanMarker;
  private mapLoadTimer?: number;
  private configRequest?: AbortController;
  private attempt = 0;
  private destroyed = false;
  private gesture?: { pointer: number; x: number; y: number };
  private readonly onlineListener = () => { if (this.mode() === 'offline') this.message.set('اتصال برقرار شد؛ برای باز کردن نقشه دوباره تلاش کنید.'); };
  private readonly offlineListener = () => {
    if (this.mode() === 'idle') return;
    this.stopRuntime();
    this.mode.set('offline');
    this.message.set('نقشه آنلاین در دسترس نیست؛ مختصات ذخیره‌شده همچنان قابل مشاهده است.');
  };

  ngAfterViewInit() {
    const measure = () => {
      const { clientWidth: x, clientHeight: y } = this.viewport.nativeElement;
      if (x > 0 && y > 0) this.size.set({ x, y });
      this.map?.resize();
    };
    this.resizeObserver = new ResizeObserver(measure);
    this.resizeObserver.observe(this.viewport.nativeElement);
    measure();
    window.addEventListener('online', this.onlineListener);
    window.addEventListener('offline', this.offlineListener);
  }
  ngOnDestroy() {
    this.destroyed = true;
    this.stopRuntime();
    this.resizeObserver?.disconnect();
    window.removeEventListener('online', this.onlineListener);
    window.removeEventListener('offline', this.offlineListener);
  }
  private removeNeshan() {
    if (this.mapLoadTimer !== undefined) window.clearTimeout(this.mapLoadTimer);
    this.mapLoadTimer = undefined;
    const map = this.map;
    this.map = undefined;
    this.marker?.remove(); this.marker = undefined;
    map?.remove();
  }
  private stopRuntime() {
    ++this.attempt;
    this.configRequest?.abort(); this.configRequest = undefined;
    this.removeNeshan();
    this.gesture = undefined;
  }
  closeMap() { this.stopRuntime(); this.mode.set('idle'); this.message.set(''); this.failedTiles.set(new Set()); }
  async openMap() {
    this.stopRuntime();
    if (!navigator.onLine) { this.mode.set('offline'); this.message.set('برای مشاهده نقشه، اتصال اینترنت لازم است.'); return; }
    const attempt = this.attempt;
    this.mode.set('loading'); this.message.set(''); this.failedTiles.set(new Set());
    const request = new AbortController(); this.configRequest = request;
    const timeout = window.setTimeout(() => request.abort(), 2500);
    let key: string | null = null;
    try {
      const response = await fetch('maps/local-config.json', { cache: 'no-store', signal: request.signal });
      if (response.ok) key = configuredNeshanKey(await response.json());
    } catch { /* Missing optional local configuration is expected. */ }
    finally { window.clearTimeout(timeout); if (this.configRequest === request) this.configRequest = undefined; }
    if (this.destroyed || attempt !== this.attempt) return;
    if (key) {
      try {
        this.sdk = await loadNeshanSdk();
        if (this.destroyed || attempt !== this.attempt) return;
        this.startNeshan(key, attempt);
        return;
      } catch {
        if (this.destroyed || attempt !== this.attempt) return;
        this.showOsm('نقشه نشان در دسترس نیست؛ نقشه پایه جایگزین شد.');
        return;
      }
    }
    this.showOsm('نقشه پایه ایران؛ رابط فارسی است، زبان برچسب‌ها از داده نقشه می‌آید.');
  }
  private showOsm(message: string) {
    this.removeNeshan();
    this.failedTiles.set(new Set());
    this.message.set(message);
    this.mode.set('osm');
  }
  private startNeshan(key: string, attempt: number) {
    if (!this.sdk) throw new Error('Map SDK unavailable');
    const c = this.center();
    const map = new this.sdk.Map({
      container: this.neshanHost.nativeElement, style: 'https://static.neshan.org/sdk/maplibre/styles/light.json',
      center: [c.lng, c.lat], zoom: this.zoom(), apiKey: key, minZoom, maxZoom,
      maxBounds: [[iranExtent.west, iranExtent.south], [iranExtent.east, iranExtent.north]],
      logoPosition: 'bottom-left', copyRightPosition: 'bottom-right', cooperativeGestures: true,
    });
    this.map = map;
    let loaded = false;
    const current = () => !this.destroyed && attempt === this.attempt && this.map === map;
    this.mapLoadTimer = window.setTimeout(() => { if (current() && !loaded) this.showOsm('نقشه نشان بارگیری نشد؛ نقشه پایه جایگزین شد.'); }, 15000);
    map.on('load', () => {
      if (!current()) return;
      loaded = true;
      if (this.mapLoadTimer !== undefined) window.clearTimeout(this.mapLoadTimer);
      this.mapLoadTimer = undefined;
      this.mode.set('neshan'); this.message.set('نقشه نشان');
      this.syncMarker(); map.resize();
    });
    map.on('error', () => {
      if (!current()) return;
      if (!loaded) this.showOsm('ارتباط با نقشه نشان برقرار نشد؛ نقشه پایه جایگزین شد.');
      else this.message.set('بخشی از داده‌های نقشه نشان در دسترس نیست.');
    });
    map.on('moveend', () => {
      if (!current()) return;
      const p = map.getCenter();
      this.center.set(regionalCenter(p)); this.zoom.set(mapZoom(map.getZoom()));
    });
    map.on('click', event => { if (current() && loaded && this.editable && event.lngLat) this.choosePoint(event.lngLat, false); });
  }
  private syncMarker() {
    if (!this.map || !this.sdk) return;
    const p = this.selection();
    if (!p) { this.marker?.remove(); this.marker = undefined; return; }
    if (!this.marker) this.marker = new this.sdk.Marker({ color: '#1C263E' }).setLngLat([p.lng, p.lat]).addTo(this.map);
    else this.marker.setLngLat([p.lng, p.lat]);
  }
  private syncFields(point: GeoPoint | null) {
    this.latitudeText.set(point ? point.lat.toFixed(6) : '');
    this.longitudeText.set(point ? point.lng.toFixed(6) : '');
  }
  private moveTo(point: GeoPoint, zoom = this.zoom()) {
    const c = regionalCenter(point), z = mapZoom(zoom);
    this.center.set(c); this.zoom.set(z);
    this.map?.jumpTo({ center: [c.lng, c.lat], zoom: z });
  }
  overview() { this.moveTo(iranOverview, minZoom); }
  focusCity(index: string) { const city = cityPresets[Number(index)]; if (index !== '' && city) this.moveTo(city.point, 13); }
  changeZoom(by: number) { this.moveTo(this.center(), this.zoom() + by); }
  pan(dx: number, dy: number) { this.moveTo(panPoint(this.center(), this.zoom(), dx, dy)); }
  locatePin() { this.moveTo(this.selection() ?? tehran, 13); }
  selectCenter() { if (this.editable) this.choosePoint(this.center(), false); }
  private choosePoint(point: GeoPoint, center: boolean) {
    if (!this.editable) return;
    const p = readPoint(point.lat.toFixed(6), point.lng.toFixed(6));
    if (!p) { this.fieldError.set('مختصات باید در محدوده تقریبی ایران باشد.'); return; }
    this.fieldError.set(''); this.selection.set(p); this.syncFields(p);
    if (center) this.moveTo(p, 13);
    this.syncMarker(); this.locationChange.emit(p);
  }
  applyCoordinates() {
    const p = readPoint(this.latitudeText(), this.longitudeText());
    if (!p) { this.fieldError.set('عرض و طول جغرافیایی معتبر در محدوده تقریبی ایران وارد کنید.'); return; }
    this.choosePoint(p, true);
  }
  clearPoint() {
    if (!this.editable) return;
    this.selection.set(null); this.syncFields(null); this.fieldError.set(''); this.syncMarker(); this.locationChange.emit(null);
  }
  beginGesture(event: PointerEvent) {
    if (!event.isPrimary || event.button !== 0) return;
    this.gesture = { pointer: event.pointerId, x: event.clientX, y: event.clientY };
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
  }
  endGesture(event: PointerEvent) {
    const start = this.gesture; this.gesture = undefined;
    if (!start || event.pointerId !== start.pointer) return;
    const dx = event.clientX - start.x, dy = event.clientY - start.y;
    if (Math.hypot(dx, dy) > 8) this.pan(-dx, -dy);
    else if (this.editable) {
      const rect = (event.currentTarget as HTMLElement).getBoundingClientRect();
      this.choosePoint(pointAtPixel(this.center(), this.zoom(), this.size(), { x: event.clientX - rect.left, y: event.clientY - rect.top }), false);
    }
  }
  cancelGesture() { this.gesture = undefined; }
  mapKeyboard(event: KeyboardEvent) {
    const keys: Record<string, () => void> = {
      ArrowLeft: () => this.pan(-96, 0), ArrowRight: () => this.pan(96, 0), ArrowUp: () => this.pan(0, -96), ArrowDown: () => this.pan(0, 96),
      '+': () => this.changeZoom(1), '-': () => this.changeZoom(-1), Enter: () => this.selectCenter(),
    };
    if (Object.hasOwn(keys, event.key)) { event.preventDefault(); keys[event.key](); }
  }
  tileFailed(key: string) { if (this.tiles().some(t => t.key === key)) this.failedTiles.update(old => new Set([...old, key])); }
  tileLoaded(key: string) { if (this.failedTiles().has(key)) this.failedTiles.update(old => { const next = new Set(old); next.delete(key); return next; }); }
}
