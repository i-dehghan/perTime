import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { createRequire } from 'node:module';
import { RelationshipQrReader } from '../src/features/relationships/infrastructure/relationship-qr-reader.ts';

const require = createRequire(import.meta.url);
const QRCode = require('qrcode'), ZXing = require('@zxing/library');
const {PNG} = require('pngjs');
const width=640,height=480;
const bitmap = gray => new ZXing.BinaryBitmap(new ZXing.HybridBinarizer(new ZXing.RGBLuminanceSource(gray,width,height)));
async function frame(payload){
  const image=await QRCode.toDataURL(payload,{width:280,margin:2,errorCorrectionLevel:'M'});
  const png=PNG.sync.read(Buffer.from(image.split(',')[1],'base64'));
  const gray=new Uint8ClampedArray(width*height).fill(255);
  const x0=(width-png.width)>>1,y0=(height-png.height)>>1;
  for(let y=0;y<png.height;y++)for(let x=0;x<png.width;x++)gray[(y+y0)*width+x+x0]=png.data[(y*png.width+x)*4];
  return gray;
}
test('real QR detector recovers aligned patterns across both opaque synthetic purposes',async()=>{
  const reader=new RelationshipQrReader();
  const original=reader.hints;
  let ordinaryFailures=0;
  // Include deterministic patterns that reproduce the pinned detector's
  // NotFound/Format/Checksum failures, not just a repeated-character token.
  for(const purpose of ['pertime:invite:v1:','pertime:v1:']){
    for(const i of [3,57,65,67,79,104,117,123,168,186,220,221,...Array.from({length:24},(_,j)=>j)]){
      const payload=purpose+createHash('sha256').update('qr-synthetic-'+i).digest('base64url');
      const gray=await frame(payload);
      try{new ZXing.QRCodeReader().decode(bitmap(gray));}catch{ordinaryFailures++;}
      assert.equal(reader.decodeBitmap(bitmap(gray)).getText(),payload);
      assert.equal(reader.hints,original);
      assert.ok(!reader.hints.has(ZXing.DecodeHintType.PURE_BARCODE));
    }
  }
  assert.ok(ordinaryFailures>0,'synthetic patterns must cover the previously failing detector');
  assert.throws(()=>reader.decodeBitmap(bitmap(new Uint8ClampedArray(width*height).fill(255))));
  assert.equal(reader.hints,original);
});
