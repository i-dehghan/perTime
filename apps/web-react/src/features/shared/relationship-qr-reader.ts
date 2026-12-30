import { BrowserQRCodeReader } from "@zxing/browser";
import {
  BinaryBitmap,
  ChecksumException,
  DecodeHintType,
  FormatException,
  NotFoundException,
} from "@zxing/library";

/**
 * Preserve native camera capture and ZXing's perspective-aware detector.
 * Certain valid module patterns cause that detector to fail even on a clean,
 * aligned frame. Try its checksum-validated pure QR path on that same frame
 * only when ordinary decoding fails. This never fabricates a result or
 * bypasses the consuming flow's purpose, expiry, consent or server checks.
 */
export class RelationshipQrReader extends BrowserQRCodeReader {
  override decodeBitmap(bitmap: BinaryBitmap) {
    try {
      return super.decodeBitmap(bitmap);
    } catch (error) {
      if (!(
        error instanceof NotFoundException ||
        error instanceof ChecksumException ||
        error instanceof FormatException
      ))
        throw error;
      const original = this.hints;
      const aligned = new Map(original);
      aligned.set(DecodeHintType.PURE_BARCODE, true);
      this.hints = aligned;
      try {
        return super.decodeBitmap(bitmap);
      } catch {
        // Preserve the original retryable failure for the native scan loop.
        throw error;
      } finally {
        this.hints = original;
      }
    }
  }
}
