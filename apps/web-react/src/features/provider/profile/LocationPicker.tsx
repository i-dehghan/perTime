import {
  useEffect,
  useRef,
  useState,
  type KeyboardEvent,
  type PointerEvent,
} from "react";
import { MapPin, Minus, Plus } from "lucide-react";
import {
  cityPresets,
  iranOverview,
  mapZoom,
  maxZoom,
  minZoom,
  osmLocationUrl,
  panPoint,
  pixelAtPoint,
  pointAtPixel,
  regionalPoint,
  selectPoint,
  tehran,
  visibleTiles,
  type GeoPoint,
  type Pixel,
} from "./map-model";

// OpenStreetMap raster imagery is loaded only following an explicit user action.
// This component never requests device geolocation or sends directory/account data.
export function LocationPicker({
  value,
  onChange,
  disabled = false,
}: {
  value: GeoPoint | null;
  onChange: (value: GeoPoint | null) => void;
  disabled?: boolean;
}) {
  const [open, setOpen] = useState(false);
  const [offline, setOffline] = useState(false);
  const [center, setCenter] = useState(
    value && regionalPoint(value) ? value : tehran,
  );
  const [zoom, setZoom] = useState(13);
  const [size, setSize] = useState<Pixel>({ x: 320, y: 240 });
  const [failures, setFailures] = useState<ReadonlySet<string>>(new Set());
  const [error, setError] = useState("");
  const viewport = useRef<HTMLDivElement>(null);
  const gesture = useRef<{ id: number; x: number; y: number } | null>(null);
  const tiles = open ? visibleTiles(center, zoom, size) : [];
  const marker =
    value && regionalPoint(value)
      ? pixelAtPoint(center, zoom, size, value)
      : null;
  useEffect(() => {
    const el = viewport.current;
    if (!el) return;
    const measure = () => {
      if (el.clientWidth && el.clientHeight)
        setSize({ x: el.clientWidth, y: el.clientHeight });
    };
    measure();
    if (typeof ResizeObserver === "undefined") return;
    const observer = new ResizeObserver(measure);
    observer.observe(el);
    return () => observer.disconnect();
  }, []);
  useEffect(() => {
    const unavailable = () => {
      setOpen(false);
      setOffline(true);
      gesture.current = null;
    };
    window.addEventListener("offline", unavailable);
    return () => window.removeEventListener("offline", unavailable);
  }, []);
  function openMap() {
    setOffline(!navigator.onLine);
    setOpen(navigator.onLine);
    setFailures(new Set());
    setError("");
  }
  function choose(point: GeoPoint) {
    if (disabled) return;
    const chosen = selectPoint(point);
    if (!chosen) {
      setError("موقعیتی در محدوده تقریبی ایران انتخاب کنید.");
      return;
    }
    setError("");
    onChange(chosen);
  }
  function move(dx: number, dy: number) {
    setCenter((previous) => panPoint(previous, zoom, dx, dy));
  }
  function keyboard(event: KeyboardEvent<HTMLDivElement>) {
    const commands: Record<string, () => void> = {
      ArrowLeft: () => move(-96, 0),
      ArrowRight: () => move(96, 0),
      ArrowUp: () => move(0, -96),
      ArrowDown: () => move(0, 96),
      "+": () => setZoom((z) => mapZoom(z + 1)),
      "-": () => setZoom((z) => mapZoom(z - 1)),
      Enter: () => choose(center),
    };
    if (Object.hasOwn(commands, event.key)) {
      event.preventDefault();
      commands[event.key]();
    }
  }
  function pointerDown(event: PointerEvent<HTMLDivElement>) {
    if (!event.isPrimary || event.button !== 0 || disabled) return;
    gesture.current = {
      id: event.pointerId,
      x: event.clientX,
      y: event.clientY,
    };
    event.currentTarget.setPointerCapture(event.pointerId);
  }
  function pointerUp(event: PointerEvent<HTMLDivElement>) {
    const start = gesture.current;
    gesture.current = null;
    if (!start || start.id !== event.pointerId || disabled) return;
    const dx = event.clientX - start.x,
      dy = event.clientY - start.y;
    if (Math.hypot(dx, dy) > 8) {
      move(-dx, -dy);
      return;
    }
    const rect = event.currentTarget.getBoundingClientRect();
    choose(
      pointAtPixel(center, zoom, size, {
        x: event.clientX - rect.left,
        y: event.clientY - rect.top,
      }),
    );
  }
  function tileState(key: string, failed: boolean) {
    setFailures((old) => {
      if (old.has(key) === failed) return old;
      const next = new Set(old);
      if (failed) next.add(key);
      else next.delete(key);
      return next;
    });
  }
  return (
    <section className="profile-map" aria-label="نقشه موقعیت کسب‌وکار">
      <div className="row spread wrap">
        <strong>نقشه ایران</strong>
        {open ? (
          <button
            className="secondary"
            type="button"
            onClick={() => {
              setOpen(false);
              gesture.current = null;
            }}
          >
            بستن نقشه
          </button>
        ) : (
          <button className="secondary" type="button" onClick={openMap}>
            نمایش نقشه ایران
          </button>
        )}
      </div>
      <div
        className={"profile-map-frame" + (open ? " open" : "")}
        ref={viewport}
      >
        {open ? (
          <>
            <div
              className="profile-map-surface"
              dir="ltr"
              tabIndex={0}
              aria-label="نقشه ایران؛ کلیک برای انتخاب، کلیدهای جهت برای حرکت"
              onKeyDown={keyboard}
              onPointerDown={pointerDown}
              onPointerUp={pointerUp}
              onPointerCancel={() => {
                gesture.current = null;
              }}
              onLostPointerCapture={() => {
                gesture.current = null;
              }}
            >
              {tiles.map((tile) => (
                <img
                  className="profile-map-tile"
                  key={tile.key}
                  src={tile.url}
                  style={{ left: tile.x, top: tile.y }}
                  alt=""
                  draggable={false}
                  referrerPolicy="strict-origin-when-cross-origin"
                  onLoad={() => tileState(tile.key, false)}
                  onError={() => tileState(tile.key, true)}
                />
              ))}
              {marker && (
                <MapPin
                  className="profile-map-pin"
                  size={32}
                  fill="#1c263e"
                  color="white"
                  strokeWidth={1.5}
                  style={{ left: marker.x, top: marker.y }}
                  aria-hidden="true"
                />
              )}
              <span className="profile-map-crosshair" aria-hidden="true">
                +
              </span>
            </div>
            <div className="profile-map-attribution" dir="ltr">
              <a
                href="https://www.openstreetmap.org/copyright"
                target="_blank"
                rel="noopener noreferrer"
              >
                © OpenStreetMap contributors
              </a>
            </div>
          </>
        ) : (
          <div className="profile-map-placeholder">
            <MapPin size={28} aria-hidden="true" />
            <strong>
              {offline ? "نقشه آنلاین در دسترس نیست" : "انتخاب موقعیت روی نقشه"}
            </strong>
            <span>
              {offline
                ? "موقعیت قبلی حفظ می‌شود."
                : "با باز کردن نقشه، درخواست تصاویر به سرویس بیرونی ارسال می‌شود."}
            </span>
          </div>
        )}
      </div>
      {open && (
        <>
          <div className="profile-map-controls">
            <button
              type="button"
              className="secondary"
              onClick={() => {
                setCenter(iranOverview);
                setZoom(minZoom);
              }}
            >
              نمای ایران
            </button>
            <button
              type="button"
              className="secondary"
              onClick={() => {
                setCenter(value && regionalPoint(value) ? value : tehran);
                setZoom(13);
              }}
            >
              {value ? "بازگشت به موقعیت" : "نمای تهران"}
            </button>
            <div className="row profile-map-zoom" dir="ltr">
              <button
                type="button"
                className="secondary"
                aria-label="کوچک‌نمایی نقشه"
                disabled={zoom <= minZoom}
                onClick={() => setZoom((z) => mapZoom(z - 1))}
              >
                <Minus size={18} />
              </button>
              <button
                type="button"
                className="secondary"
                aria-label="بزرگ‌نمایی نقشه"
                disabled={zoom >= maxZoom}
                onClick={() => setZoom((z) => mapZoom(z + 1))}
              >
                <Plus size={18} />
              </button>
            </div>
          </div>
          <div className="profile-map-arrows" dir="ltr" aria-label="حرکت نقشه">
            {(
              [
                ["←", "حرکت به چپ", -96, 0],
                ["↑", "حرکت به بالا", 0, -96],
                ["↓", "حرکت به پایین", 0, 96],
                ["→", "حرکت به راست", 96, 0],
              ] as const
            ).map(([glyph, label, dx, dy]) => (
              <button
                key={glyph}
                className="secondary"
                type="button"
                aria-label={label}
                onClick={() => move(dx, dy)}
              >
                {glyph}
              </button>
            ))}
          </div>
          <label className="field">
            <span>رفتن به مرکز شهر</span>
            <select
              defaultValue=""
              onChange={(event) => {
                if (event.target.value === "") return;
                const city = cityPresets[Number(event.target.value)];
                if (city) {
                  setCenter(city.point);
                  setZoom(13);
                }
              }}
            >
              <option value="">انتخاب شهر</option>
              {cityPresets.map((city, i) => (
                <option key={city.name} value={i}>
                  {city.name}
                </option>
              ))}
            </select>
          </label>
          <button
            type="button"
            className="primary"
            disabled={disabled}
            onClick={() => choose(center)}
          >
            انتخاب مرکز نقشه
          </button>
          <p className="muted">
            نقشه را جابه‌جا کنید و روی محل کسب‌وکار بزنید؛ یا مرکز نقشه را
            انتخاب کنید.
          </p>
          {tiles.some((tile) => failures.has(tile.key)) && (
            <p className="muted" role="status">
              بخشی از نقشه بارگیری نشد. اتصال را بررسی کنید؛ موقعیت قبلی حفظ
              می‌شود.
            </p>
          )}
        </>
      )}
      <p
        className="muted"
        aria-live="polite"
        data-testid="profile-location-status"
      >
        {value
          ? "موقعیت انتخاب شد؛ برای ثبت نهایی اطلاعات را ذخیره کنید."
          : "هنوز موقعیتی انتخاب نشده است."}
      </p>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {value && (
        <button
          className="secondary"
          type="button"
          disabled={disabled}
          onClick={() => {
            onChange(null);
            setError("");
          }}
        >
          پاک کردن موقعیت
        </button>
      )}
      <p className="muted">ثبت موقعیت کسب‌وکار اختیاری است.</p>
      {value && (
        <a
          className="profile-map-link"
          href={osmLocationUrl(value, zoom)}
          target="_blank"
          rel="noopener noreferrer"
        >
          باز کردن موقعیت در OpenStreetMap
        </a>
      )}
    </section>
  );
}
