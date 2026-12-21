import { lstat, readFile, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const MAX_FONT_BYTES = 2 * 1024 * 1024;

async function readRegularFile(path, maxBytes) {
  const stat = await lstat(path);
  if (!stat.isFile() || stat.size === 0 || stat.size > maxBytes) {
    throw new Error('Expected a nonempty regular file within the size limit.');
  }
  return readFile(path);
}

async function selectFont(directory, weightName) {
  for (const [extension, signature, format] of [
    ['woff2', 'wOF2', 'woff2'], ['woff', 'wOFF', 'woff'],
  ]) {
    const name = `${weightName}.${extension}`;
    let bytes;
    try {
      bytes = await readRegularFile(join(directory, name), MAX_FONT_BYTES);
    } catch (error) {
      if (error.code === 'ENOENT') continue;
      throw error;
    }
    const headerLength = extension === 'woff2' ? 48 : 44;
    if (bytes.length < headerLength || bytes.toString('ascii', 0, 4) !== signature ||
        bytes.readUInt32BE(8) !== bytes.length) {
      throw new Error(`Invalid Web Open Font container: ${name}.`);
    }
    return { name, format };
  }
  throw new Error(`Missing authorized ${weightName}.woff2 or ${weightName}.woff.`);
}

export async function prepareLicensedFont(directory) {
  const license = await readRegularFile(join(directory, 'FontLicense.txt'), 64 * 1024);
  if (!license.toString('utf8').trim()) throw new Error('FontLicense.txt must not be blank.');
  const regular = await selectFont(directory, 'regular');
  const bold = await selectFont(directory, 'bold');
  const fontFace = (font, weight) =>
    `@font-face { font-family: 'PerTime IranSans'; src: url('./${font.name}') format('${font.format}'); font-style: normal; font-weight: ${weight}; font-display: swap; }`;
  const css = [
    fontFace(regular, 400), fontFace(bold, 700),
    "body { --pertime-font-family: 'PerTime IranSans', 'IRANSansX', 'IRANSans', 'Iran Sans', 'Vazirmatn', Tahoma, sans-serif; }",
    '',
  ].join('\n');
  await writeFile(join(directory, 'iran-sans.css'), css, { mode: 0o600 });
  return css;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  try {
    await prepareLicensedFont(fileURLToPath(new URL('../.licensed-fonts/', import.meta.url)));
    console.log('Prepared private licensed-font configuration. Verify project-specific rights before distributing this build.');
  } catch (error) {
    console.error(`Licensed font preparation failed: ${error.message}`);
    process.exitCode = 1;
  }
}
