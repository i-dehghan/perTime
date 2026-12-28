import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const source=(p)=>readFileSync(new URL('../src/features/'+p,import.meta.url),'utf8');

test('provider business image controls are a square avatar with a hidden picker and deletion confirmation',()=>{
 const template=source('provider/ui/preview-setup.html'),css=source('design-preview/design-preview.scss');
 assert.match(template,/business-photo-trigger[^>]*aria-haspopup="dialog"/);
 assert.match(template,/type="file" hidden/);
 assert.match(template,/photoMenu\.set\('confirm'\)/);
 assert.match(template,/\(click\)="removePhoto\(\)"/);
 assert.ok(template.indexOf('business-photo-editor')<template.indexOf('business-profile-form'));
 assert.match(css,/\.business-photo-trigger\{[^}]*inline-size:112px;block-size:112px;aspect-ratio:1/);
 assert.match(css,/\.business-photo-trigger img\{[^}]*object-fit:cover/);
});

test('editable business map offers map selection and clearing without manual coordinate inputs',()=>{
 const map=source('shared/iran-map.html');
 assert.doesNotMatch(map,/latitudeText|longitudeText|applyCoordinates|عرض جغرافیایی|طول جغرافیایی/);
 assert.match(map,/\(click\)="selectCenter\(\)"/);
 assert.match(map,/\(pointerup\)="endGesture\(\$event\)"/);
 assert.match(map,/\(click\)="clearPoint\(\)"/);
});

test('commerce and support use common responsive operational page, feedback and embedded admin theme',()=>{
 for(const file of ['commerce/ui/wallet-panel.html','commerce/ui/subscription-panel.html','support/ui/support-panel.html']){
  const html=source(file);
  assert.match(html,/pt-operational-page/);
  assert.match(html,/\[class\.pt-embedded\]="embedded\(\)"/);
  assert.match(html,/pertime-mobile-page-header/);
  assert.match(html,/data-pt-feedback="error"/);
  assert.match(html,/data-pt-feedback="loading"/);
 }
 const css=source('shared/_operational-surfaces.scss');
 assert.match(css,/pertime-admin-panel \.admin-shell/);
 assert.match(css,/prefers-reduced-motion:reduce/);
});
