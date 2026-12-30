// @vitest-environment node
import { createHash } from "node:crypto";
import { describe, expect, it } from "vitest";
import QRCode from "qrcode";
import { BrowserQRCodeReader } from "@zxing/browser";
import {
  BinaryBitmap,
  HybridBinarizer,
  RGBLuminanceSource,
  DecodeHintType,
} from "@zxing/library";
import { RelationshipQrReader } from "./relationship-qr-reader";
import { createRequire } from "node:module";

// Use the renderer's bundled PNG decoder without adding another dependency.
const { PNG } = createRequire(import.meta.url)("pngjs") as {
  PNG: {
    sync: {
      read(input: Buffer): { width: number; height: number; data: Uint8Array };
    };
  };
};
const indexes = Array.from({ length: 240 }, (_, i) => i);

function bitmap(pixels: Uint8ClampedArray<ArrayBuffer>) {
  return new BinaryBitmap(
    new HybridBinarizer(new RGBLuminanceSource(pixels, 640, 480)),
  );
}

describe("relationship QR frame decoding", () => {
  for (const purpose of ["pertime:invite:v1:", "pertime:v1:"]) {
    it(`decodes 240 deterministic valid ${purpose} grants without replacing real capture`, async () => {
      const reader = new RelationshipQrReader();
      let ordinaryFailures = 0;
      for (const index of indexes) {
        const payload =
          purpose +
          createHash("sha256")
            .update("qr-synthetic-" + index)
            .digest("base64url");
        const rendered = await QRCode.toDataURL(payload, {
          width: 280,
          margin: 2,
          errorCorrectionLevel: "M",
        });
        const image = PNG.sync.read(
          Buffer.from(rendered.split(",")[1], "base64"),
        );
        const pixels = new Uint8ClampedArray(640 * 480).fill(255);
        for (let y = 0; y < image.height; y++)
          for (let x = 0; x < image.width; x++)
            pixels[(y + 100) * 640 + x + 180] =
              image.data[(y * image.width + x) * 4];
        try {
          expect(
            new BrowserQRCodeReader().decodeBitmap(bitmap(pixels)).getText(),
          ).toBe(payload);
        } catch {
          ordinaryFailures++;
        }
        expect(reader.decodeBitmap(bitmap(pixels)).getText()).toBe(payload);
        expect(reader.hints?.has(DecodeHintType.PURE_BARCODE)).not.toBe(true);
      }
      expect(ordinaryFailures).toBeGreaterThan(0);
    }, 120000);
  }

  it("does not decode an empty camera frame", () => {
    const reader = new RelationshipQrReader();
    expect(() =>
      reader.decodeBitmap(bitmap(new Uint8ClampedArray(640 * 480).fill(255))),
    ).toThrow();
    expect(reader.hints?.has(DecodeHintType.PURE_BARCODE)).not.toBe(true);
  });
});
