import { useEffect, useRef, useState } from "react";
import type { IScannerControls } from "@zxing/browser";
import { ScanLine } from "lucide-react";
import { Button, ErrorBox } from "./ui";
import { fa } from "../../lib/locale";
export interface Grant {
  code: string;
  expiresUtc: string;
}
export function GrantView({ grant }: { grant: Grant }) {
  const [image, setImage] = useState(""),
    [left, setLeft] = useState(0),
    [error, setError] = useState<unknown>(null);
  useEffect(() => {
    let alive = true;
    setImage("");
    setError(null);
    import("qrcode")
      .then(({ default: QRCode }) =>
        QRCode.toDataURL(grant.code, {
          width: 280,
          margin: 2,
          errorCorrectionLevel: "M",
        }),
      )
      .then((data) => {
        if (alive) setImage(data);
      })
      .catch((e) => {
        if (alive) setError(e);
      });
    const tick = () =>
      setLeft(
        Math.max(
          0,
          Math.ceil((Date.parse(grant.expiresUtc) - Date.now()) / 1000),
        ),
      );
    tick();
    const t = setInterval(tick, 250);
    return () => {
      alive = false;
      clearInterval(t);
    };
  }, [grant]);
  if (error !== null) return <ErrorBox error={error} />;
  return left > 0 ? (
    <div className="qr-view">
      {image && <img src={image} alt="کد QR یک‌بارمصرف" />}
      <p>اعتبار کد: {fa(left)} ثانیه</p>
      <details>
        <summary>نمایش متن کد</summary>
        <code dir="ltr">{grant.code}</code>
        <Button
          className="secondary"
          onClick={() => void navigator.clipboard.writeText(grant.code)}
        >
          کپی کد
        </Button>
      </details>
    </div>
  ) : (
    <p className="muted">اعتبار کد به پایان رسیده است.</p>
  );
}
export function CodeScanner({ onCode }: { onCode: (value: string) => void }) {
  const [active, setActive] = useState(false),
    [error, setError] = useState<unknown>(null);
  const video = useRef<HTMLVideoElement>(null),
    controls = useRef<IScannerControls | undefined>(undefined),
    onCodeRef = useRef(onCode);
  onCodeRef.current = onCode;
  useEffect(() => {
    if (!active || !video.current) return;
    let disposed = false,
      decoded = false;
    const el = video.current;
    const stop = () => {
      controls.current?.stop();
      if (el.srcObject instanceof MediaStream)
        el.srcObject.getTracks().forEach((t) => t.stop());
      el.srcObject = null;
    };
    import("./relationship-qr-reader")
      .then(async ({ RelationshipQrReader }) => {
        if (disposed) return;
        const c = await new RelationshipQrReader().decodeFromVideoDevice(
          undefined,
          el,
          (result) => {
            if (result && !disposed && !decoded) {
              decoded = true;
              onCodeRef.current(result.getText());
              setActive(false);
              stop();
            }
          },
        );
        if (disposed || decoded) c.stop();
        else controls.current = c;
      })
      .catch(() => {
        if (!disposed) {
          stop();
          setError(new Error("دوربین در دسترس نیست؛ کد را دستی وارد کنید."));
          setActive(false);
        }
      });
    return () => {
      disposed = true;
      stop();
    };
  }, [active]);
  return (
    <>
      {active ? (
        <>
          <video className="scanner" ref={video} muted playsInline />
          <Button className="secondary" onClick={() => setActive(false)}>
            بستن دوربین
          </Button>
        </>
      ) : (
        <Button
          className="secondary"
          onClick={() => {
            setError(null);
            setActive(true);
          }}
        >
          <ScanLine size={18} />
          اسکن QR
        </Button>
      )}
      {error !== null && <ErrorBox error={error} />}
    </>
  );
}
