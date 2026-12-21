import assert from 'node:assert/strict';
import { mkdtemp, writeFile, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { prepareLicensedFont } from '../scripts/prepare-licensed-font.mjs';

const fixture = async (t) => {
  const directory = await mkdtemp(join(tmpdir(), 'pertime-font-test-'));
  t.after(() => rm(directory, { recursive: true, force: true }));
  return directory;
};
const woffHeader = (signature) => {
  const bytes = Buffer.alloc(signature === 'wOF2' ? 48 : 44);
  bytes.write(signature);
  bytes.writeUInt32BE(bytes.length, 8);
  return bytes;
};
test('licensed preparation refuses missing license or font', async (t) => {
  const dir = await fixture(t);
  await assert.rejects(prepareLicensedFont(dir), /FontLicense/);
  await writeFile(join(dir, 'FontLicense.txt'), 'synthetic test notice');
  await assert.rejects(prepareLicensedFont(dir), /Missing authorized regular/);
});
test('licensed preparation rejects malformed WOFF containers', async (t) => {
  const dir = await fixture(t);
  await writeFile(join(dir, 'FontLicense.txt'), 'synthetic test notice');
  await writeFile(join(dir, 'regular.woff2'), 'bad font');
  await assert.rejects(prepareLicensedFont(dir), /Invalid Web Open Font/);
});
test('licensed preparation maps WOFF/WOFF2 weights and keeps fallback', async (t) => {
  const dir = await fixture(t);
  await writeFile(join(dir, 'FontLicense.txt'), 'synthetic test notice');
  await writeFile(join(dir, 'regular.woff'), woffHeader('wOFF'));
  await writeFile(join(dir, 'bold.woff2'), woffHeader('wOF2'));
  const css = await prepareLicensedFont(dir);
  assert.match(css, /regular\.woff'\) format\('woff'\).*font-weight: 400/);
  assert.match(css, /bold\.woff2'\) format\('woff2'\).*font-weight: 700/);
  assert.match(css, /--pertime-font-family: 'PerTime IranSans'.*'Vazirmatn'/);
  assert.equal(await readFile(join(dir, 'iran-sans.css'), 'utf8'), css);
});
