import { AfterViewInit, Component, computed, ElementRef, EventEmitter, Input, OnDestroy, Output, signal, ViewChild } from '@angular/core';
import { cityPresets, iranOverview, mapZoom, maxZoom, minZoom, osmLocationUrl, panPoint, pixelAtPoint, pointAtPixel, readPoint, regionalCenter, regionalPoint, tehran, visibleTiles, type GeoPoint, type Pixel } from './domain/iran-map-model';

type Mode = 'idle' | 'osm' | 'offline';
@Component({ selector: 'pertime-iran-map', templateUrl: './iran-map.html', styleUrl: './iran-map.scss' })
export class IranMap implements AfterViewInit, OnDestroy {
  @Input() editable = false;
  @Input() set location(point: GeoPoint | null) {
    const next = point && regionalPoint(point) ? point : null;
    if (this.selection()?.lat === next?.lat && this.selection()?.lng === next?.lng) return;
    this.selection.set(next);
    this.syncFields(next);
    this.closeMap();
    this.moveTo(next ?? tehran, 13);
  }
  @Output() readonly locationChange = new EventEmitter<GeoPoint | null>();
  @ViewChild('viewport', { static: true }) private viewport!: ElementRef<HTMLElement>;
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
    };
    this.resizeObserver = new ResizeObserver(measure);
    this.resizeObserver.observe(this.viewport.nativeElement);
    measure();
    window.addEventListener('online', this.onlineListener);
    window.addEventListener('offline', this.offlineListener);
  }
  ngOnDestroy() {
    this.stopRuntime();
    this.resizeObserver?.disconnect();
    window.removeEventListener('online', this.onlineListener);
    window.removeEventListener('offline', this.offlineListener);
  }
  private stopRuntime() { this.gesture = undefined; }
  closeMap() { this.stopRuntime(); this.mode.set('idle'); this.message.set(''); this.failedTiles.set(new Set()); }
  openMap() {
    this.stopRuntime();
    if (!navigator.onLine) { this.mode.set('offline'); this.message.set('برای مشاهده نقشه، اتصال اینترنت لازم است.'); return; }
    // Only the visible OpenStreetMap raster tiles are fetched, after an explicit
    // user action. No API key, SDK request, map-provider fallback or prefetch.
    this.failedTiles.set(new Set());
    this.mode.set('osm');
    this.message.set('نقشه OpenStreetMap؛ زبان نام مکان‌ها از داده نقشه می‌آید.');
  }
  private syncFields(point: GeoPoint | null) {
    this.latitudeText.set(point ? point.lat.toFixed(6) : '');
    this.longitudeText.set(point ? point.lng.toFixed(6) : '');
  }
  private moveTo(point: GeoPoint, zoom = this.zoom()) {
    const c = regionalCenter(point), z = mapZoom(zoom);
    this.center.set(c); this.zoom.set(z);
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
    this.locationChange.emit(p);
  }
  applyCoordinates() {
    const p = readPoint(this.latitudeText(), this.longitudeText());
    if (!p) { this.fieldError.set('عرض و طول جغرافیایی معتبر در محدوده تقریبی ایران وارد کنید.'); return; }
    this.choosePoint(p, true);
  }
  clearPoint() {
    if (!this.editable) return;
    this.selection.set(null); this.syncFields(null); this.fieldError.set(''); this.locationChange.emit(null);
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
