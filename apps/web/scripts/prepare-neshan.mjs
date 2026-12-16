import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

// Optional SDK installation is isolated from the Angular dependency tree.
const web = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const sdk = resolve(web, '../../.tooling/neshan-sdk/node_modules/@neshan-maps-platform/maplibre-sdk');
const target = join(web, 'public/maps/vendor');
const expected = '6.16.0';
const assets = ['neshan-maplibre-sdk.umd.js', 'neshan-maplibre-sdk.css'];
const metadataPath = join(sdk, 'package.json');
if (!existsSync(metadataPath)) throw new Error('Install the optional SDK first: npm install --prefix .tooling/neshan-sdk --ignore-scripts --save-exact @neshan-maps-platform/maplibre-sdk@6.16.0 (from repository root)');
const metadata = JSON.parse(readFileSync(metadataPath, 'utf8'));
if (metadata.name !== '@neshan-maps-platform/maplibre-sdk' || metadata.version !== expected) throw new Error('Unexpected Neshan SDK package or version');
for (const name of assets) if (!existsSync(join(sdk, 'dist', name))) throw new Error(`SDK asset not found: ${name}`);
mkdirSync(target, { recursive: true });
for (const name of assets) copyFileSync(join(sdk, 'dist', name), join(target, name));
for (const name of readdirSync(sdk).filter(name => /^(license|notice|copying)(\.|$)/i.test(name))) copyFileSync(join(sdk, name), join(target, name));
console.log(`Neshan SDK ${expected} prepared. Configure maps/local-config.json with your domain-restricted public Web Map key, then rebuild Angular.`);
