import test from 'node:test';
import assert from 'node:assert/strict';
import { createPreviewData, activeCategory, categoriesOf, servicesOf, fieldsOf, validateCatalog, validateField, splitOptions } from '../src/features/catalog/domain/preview-catalog-model.ts';
import { parseDay, isoDay, monthCells, shiftMonth } from '../src/features/shared/domain/jalali-date.ts';
import { validVisitDates, canonicalMobile } from '../src/features/provider/domain/provider-client-model.ts';
const entry=(id,values,active=true)=>({id,values,active,created:new Date(2026,0,1)});
const field=(type,required=true,options=[])=>({id:42,label:'test',type,required,options});

test('seeded services and fields are scoped to active categories',()=>{const d=createPreviewData();assert.equal(categoriesOf(d).length,2);assert.equal(servicesOf(d,'1').length,3);assert.equal(servicesOf(d,'2').length,4);assert.equal(fieldsOf(d,'2')[0].type,'number');assert.equal(fieldsOf(d,'1').length,0);});
test('inactive category hides services, fields and descendants',()=>{const d=createPreviewData();d.categories.push(entry(3,{name:'child',parent:'2'}));d.categories[1].active=false;assert.equal(activeCategory(d,'3'),false);assert.equal(servicesOf(d,'2').length,0);assert.equal(fieldsOf(d,'2').length,0);});
test('category cannot be its own ancestor',()=>{const d=createPreviewData();d.categories.push(entry(3,{name:'child',parent:'2'}));assert.ok(validateCatalog(d,'categories',{name:'خدمات خودرو',parent:'3'},2));assert.ok(validateCatalog(d,'categories',{name:'خدمات خودرو',parent:'2'},2));});
test('duplicate services in same category are rejected',()=>{const d=createPreviewData();assert.ok(validateCatalog(d,'services',{name:'تعویض روغن',category:'2'},null));assert.equal(validateCatalog(d,'services',{name:'تعویض روغن',category:'1'},null),null);});
test('catalog rejects dangling category IDs',()=>{const d=createPreviewData();assert.ok(validateCatalog(d,'services',{name:'new',category:'999'},null));assert.ok(validateCatalog(d,'fields',{name:'new',category:''},null));});
test('choice fields require at least two unique options',()=>{const d=createPreviewData();const f={name:'نوع',category:'1',type:'انتخابی',required:'بله',options:'الف، الف'};assert.ok(validateCatalog(d,'fields',f,null));assert.equal(validateCatalog(d,'fields',{...f,options:'الف، ب'},null),null);assert.deepEqual(splitOptions(' الف، ب، الف '),['الف','ب']);});
test('admin-created fields are immediately available in the category',()=>{const d=createPreviewData();d.fields.push(entry(99,{name:'رنگ',category:'1',type:'انتخابی',required:'بله',options:'قرمز، آبی'}));assert.deepEqual(fieldsOf(d,'1')[0],{id:99,label:'رنگ',type:'select',required:true,options:['قرمز','آبی']});});
test('required and optional fields are validated',()=>{assert.equal(validateField(field('text'),' ').valid,false);assert.equal(validateField(field('text',false),' ').valid,true);assert.equal(validateField(field('text'),'سلام').valid,true);});
test('numeric values accept Persian and Arabic digits and reject malformed values',()=>{assert.deepEqual(validateField(field('number'),'۱۲٣٫۵'),{value:'123.5',valid:true});assert.equal(validateField(field('number'),'1e3').valid,false);assert.equal(validateField(field('number'),'الف').valid,false);});
test('choice values must belong to their snapshot options',()=>{assert.equal(validateField(field('select',true,['الف','ب']),'ب').valid,true);assert.equal(validateField(field('select',true,['الف','ب']),'ج').valid,false);});
test('valid ISO date-only values round trip and invalid dates are rejected',()=>{assert.equal(isoDay(parseDay('2024-02-29')),'2024-02-29');assert.equal(parseDay('2025-02-29'),null);assert.equal(parseDay('2026-04-31'),null);assert.equal(parseDay('1405/01/01'),null);});
test('Persian leap Esfand has 30 days and rolls into Farvardin',()=>{const dates=monthCells(parseDay('2025-03-19')).filter(Boolean);assert.equal(dates.length,30);assert.equal(isoDay(dates.at(-1)),'2025-03-20');assert.equal(isoDay(shiftMonth(dates[0],1)),'2025-03-21');});
test('Persian ordinary Esfand has 29 days',()=>{const dates=monthCells(parseDay('2026-03-19')).filter(Boolean);assert.equal(dates.length,29);});
test('calendar grid starts on Saturday and has valid dates for every month',()=>{for(let m=1;m<=12;m++){const date=parseDay(`2026-${String(m).padStart(2,'0')}-15`);const cells=monthCells(date);const first=cells.findIndex(Boolean);assert.equal(first,(cells[first].getDay()+1)%7);assert.ok(cells.filter(Boolean).length>=29&&cells.filter(Boolean).length<=31);assert.equal(new Set(cells.filter(Boolean).map(isoDay)).size,cells.filter(Boolean).length);}});
test('visit date must not be in the future and next visit must be later',()=>{assert.equal(validVisitDates('2026-12-14','2026-12-15','2026-12-14'),true);assert.equal(validVisitDates('2026-12-14','2026-12-14','2026-12-14'),false);assert.equal(validVisitDates('2026-12-15','','2026-12-14'),false);});
test('mobile canonicalization remains compatible',()=>{assert.equal(canonicalMobile('۰۹۱۲۱۲۳۴۵۶۷'),'09121234567');assert.equal(canonicalMobile('+989121234567'),'09121234567');assert.equal(canonicalMobile('123'),null);});

import { frames } from '../src/features/design-preview/frame-inventory.ts';
import { customer, provider } from '../src/features/design-preview/preview-screens.ts';
test('all 63 export IDs are unique and have positive dimensions',()=>{assert.equal(frames.length,63);assert.deepEqual(frames.map(f=>f.frame),Array.from({length:63},(_,i)=>i));assert.ok(frames.every(f=>f.width>0&&f.height>0));});
test('candidate routes refer to existing preview screen definitions or access routes',()=>{for(const f of frames){const [,role,key]=f.route.split('/');assert.ok(role==='customer'||role==='provider');assert.ok(!key||['login','code','home'].includes(key)||Object.hasOwn(role==='customer'?customer:provider,key),f.route);}});

import { toggleSaved, validWorkHours } from '../src/features/design-preview/preview-interactions.ts';
test('bookmark toggle is immutable and does not duplicate ids',()=>{const old=['1'];assert.deepEqual(toggleSaved(old,'2'),['1','2']);assert.deepEqual(toggleSaved(old,'1'),[]);assert.deepEqual(old,['1']);});
test('work hours reject overlaps, invalid clock values and missing weekdays',()=>{const day={enabled:true,start:'09:00',end:'13:00',second:true,start2:'13:00',end2:'18:00'};const days=Array.from({length:7},()=>({...day}));assert.equal(validWorkHours(days),true);assert.equal(validWorkHours(days.slice(0,6)),false);days[0].start2='12:59';assert.equal(validWorkHours(days),false);days[0].enabled=false;assert.equal(validWorkHours(days),true);days[1].end='24:00';assert.equal(validWorkHours(days),false);});

import { readFileSync } from 'node:fs';
const source=(p)=>readFileSync(new URL('../src/features/'+p,import.meta.url),'utf8');
test('all configured preview screen kinds resolve in the feature shell',()=>{const shell=source('design-preview/design-preview.html');const kinds=new Set([...Object.values(customer),...Object.values(provider)].map(s=>s.kind));for(const kind of kinds)assert.ok(shell.includes("@case ('"+kind+"')"),kind);});
test('feature templates preserve all branches and avoid Gregorian native date pickers',()=>{const files=['provider/ui/provider-operations.html','provider/ui/provider-clients.html','customer/ui/customer-business.html','provider/ui/preview-setup.html','shared/preview-messaging.html','access/ui/preview-profile.html'];const body=files.map(source).join('\n');const kinds=[...new Set([...Object.values(customer),...Object.values(provider)].map(s=>s.kind))].filter(k=>k!=='scanner');for(const kind of kinds)assert.equal(body.split("@case ('"+kind+"')").length-1,1,kind);assert.doesNotMatch(body,/type=["']date["']/);});

import { demoBusinesses, filterBusinesses, resolveBusiness, forBusiness, businessRating, isBusinessOpen, seedCustomerVisits, isInCurrentWeek, filterVisits, normalizeSearch } from '../src/features/customer/domain/business-directory-model.ts';
const demoCards=()=>demoBusinesses.map(b=>({...b,categoryName:b.categoryId==='1'?'آرایشی و بهداشتی':'خدمات خودرو',services:[]}));
test('business IDs are independent of category IDs and stable within the fixture',()=>{
  const cards=demoCards();assert.equal(cards.length,6);assert.equal(new Set(cards.map(b=>b.id)).size,6);
  assert.equal(cards.filter(b=>b.categoryId==='1').length,3);assert.equal(cards.filter(b=>b.categoryId==='2').length,3);
});
test('directory filters combine category, normalized Persian search and saved business IDs',()=>{
  const cards=demoCards();assert.deepEqual(filterBusinesses(cards,'','1',['beauty-1']).map(b=>b.id),['beauty-1']);
  assert.deepEqual(filterBusinesses(cards,'  سالن نمونه آرا ','1').map(b=>b.id),['beauty-1']);
  assert.equal(filterBusinesses(cards,'سالن','2').length,0);assert.equal(filterBusinesses(cards,'','',[]).length,0);
  assert.equal(normalizeSearch('كسب‌وكار  علي'),'کسب وکار علی');
});
test('business lookup defaults only for a route without an explicit business ID',()=>{
  const cards=demoCards();assert.equal(resolveBusiness(cards,null).id,'car-1');assert.equal(resolveBusiness(cards,'beauty-2').id,'beauty-2');
  assert.equal(resolveBusiness(cards,'missing'),undefined);assert.equal(resolveBusiness([],null),undefined);
});
test('bookmarks in the same category do not affect one another',()=>{
  const cards=demoCards();let saved=toggleSaved([],'beauty-1');assert.deepEqual(filterBusinesses(cards,'','1',saved).map(b=>b.id),['beauty-1']);
  saved=toggleSaved(saved,'beauty-2');assert.equal(filterBusinesses(cards,'','1',saved).length,2);
  saved=toggleSaved(saved,'beauty-1');assert.deepEqual(filterBusinesses(cards,'','1',saved).map(b=>b.id),['beauty-2']);
});
test('ratings and reviews are scoped to a business, not its category',()=>{
  const [a,b]=demoCards();const before=businessRating(b,[]);const reviews=[{id:100,businessId:a.id,name:'sample',stars:5,comment:'sample'}];
  assert.equal(businessRating(a,reviews).count,businessRating(a,[]).count+1);assert.deepEqual(businessRating(b,reviews),before);
  assert.equal(forBusiness(reviews,b.id).length,0);assert.equal(forBusiness(reviews,a.id).length,1);
});
test('Tehran opening hours honor interval boundaries, lunch break and Friday closure',()=>{
  const business=demoBusinesses.find(b=>b.id==='car-1');
  assert.equal(isBusinessOpen(business,new Date('2026-12-12T04:30:00Z')),true);
  assert.equal(isBusinessOpen(business,new Date('2026-12-12T09:30:00Z')),false);
  assert.equal(isBusinessOpen(business,new Date('2026-12-12T11:30:00Z')),true);
  assert.equal(isBusinessOpen(business,new Date('2026-12-11T06:30:00Z')),false);
});
test('seeded appointments are isolated by business and dashboard filtering uses Persian week boundaries',()=>{
  const now=new Date(2026,11,15,12);const visits=seedCustomerVisits(now);const cards=demoCards();
  assert.equal(forBusiness(visits,'car-1').length,2);assert.equal(forBusiness(visits,'beauty-1').length,1);
  assert.equal(filterVisits(visits,cards,'','today','active',now).length,1);
  assert.equal(filterVisits(visits,cards,'مرکز نمونه خودرو','all','all',now).length,2);
  assert.equal(isInCurrentWeek(new Date(2026,11,12,12),now),true);assert.equal(isInCurrentWeek(new Date(2026,11,18,12),now),true);assert.equal(isInCurrentWeek(new Date(2026,11,19,12),now),false);
  const updated=visits.map(v=>v.id===1?{...v,status:'cancelled'}:v);assert.equal(filterVisits(updated,cards,'','today','active',now).length,0);
});
test('customer directory and booking templates carry explicit business identities',()=>{
  const directory=source('customer/ui/business-directory.html');const business=source('customer/ui/customer-business.html');const home=source('customer/ui/customer-home.html');
  assert.match(directory,/business:b\.id/);assert.match(directory,/savedIds\(\)\.includes\(b\.id\)/);assert.match(business,/business:b\.id,service:service\.id/);assert.match(home,/business:item\.businessId,visit:item\.id/);
});

import { parseCoordinate, readPoint, regionalPoint, regionalCenter, tehran, iranOverview, iranExtent, mapZoom, minZoom, maxZoom, project, unproject, panPoint, pointAtPixel, pixelAtPoint, visibleTiles, osmLocationUrl, storedBusinessPoint } from '../src/features/shared/domain/iran-map-model.ts';
const near=(a,b)=>Math.abs(a-b)<0.000001;
test('map coordinates accept Persian and Arabic digits and validate the approximate Iran extent',()=>{
  assert.equal(parseCoordinate(' ۳۵٫۶۸۹۲ '),35.6892);assert.equal(parseCoordinate('٥١.٣٨٩'),51.389);
  assert.deepEqual(readPoint('۳۵٫۶۸۹۲','۵۱٫۳۸۹'),tehran);
  for(const s of ['','Infinity','NaN','1e2','35.3.2','51,23','+35','abc'])assert.equal(parseCoordinate(s),null,s);
  assert.equal(readPoint('200','51'),null);assert.equal(readPoint('35','10'),null);assert.equal(readPoint('35','64.0001'),null);
  assert.equal(regionalPoint({lat:NaN,lng:51}),false);
});
test('Mercator projection round trips Iranian coordinates at all supported zoom levels',()=>{
  for(let z=minZoom;z<=maxZoom;z++)for(const p of [tehran,iranOverview,{lat:38.1,lng:46.3}]){
    const back=unproject(project(p,z),z);assert.ok(near(back.lat,p.lat)&&near(back.lng,p.lng));
  }
  assert.equal(mapZoom(-1),minZoom);assert.equal(mapZoom(500),maxZoom);assert.equal(mapZoom(NaN),12);
});
test('map pixel selection and marker position use the same coordinate transforms',()=>{
  const size={x:296,y:240},pixel={x:78,y:156};
  const p=pointAtPixel(tehran,13,size,pixel);const back=pixelAtPoint(tehran,13,size,p);
  assert.ok(near(back.x,pixel.x)&&near(back.y,pixel.y));
  const center=pointAtPixel(tehran,13,size,{x:148,y:120});assert.ok(near(center.lat,tehran.lat)&&near(center.lng,tehran.lng));
});
test('map panning remains in the regional extent and uses geographic directions',()=>{
  assert.ok(panPoint(tehran,13,100,0).lng>tehran.lng);assert.ok(panPoint(tehran,13,0,-100).lat>tehran.lat);
  assert.deepEqual(regionalCenter({lat:100,lng:100}),{lat:iranExtent.north,lng:iranExtent.east});
  assert.ok(regionalPoint(panPoint(tehran,4,1e9,1e9)));
});
test('raster map only requests tiles intersecting the current viewport',()=>{
  for(const z of [4,13,18]){
    const size={x:360,y:240},tiles=visibleTiles(tehran,z,size);
    assert.ok(tiles.length>0&&tiles.length<=6);assert.equal(new Set(tiles.map(t=>t.key)).size,tiles.length);
    for(const t of tiles){assert.match(t.url,new RegExp(`^https://tile\\.openstreetmap\\.org/${z}/\\d+/\\d+\\.png$`));assert.ok(t.x<size.x&&t.x+256>0&&t.y<size.y&&t.y+256>0);}
  }
  assert.deepEqual(visibleTiles(tehran,12,{x:100000,y:100000}),[]);
  assert.deepEqual(visibleTiles({lat:0,lng:0},12,{x:360,y:240}),[]);
});
test('each sample business has an independent regional marker and a safe map link',()=>{
  assert.ok(demoBusinesses.every(b=>regionalPoint(b.location)));
  assert.equal(new Set(demoBusinesses.map(b=>`${b.location.lat}/${b.location.lng}`)).size,demoBusinesses.length);
  const url=new URL(osmLocationUrl(tehran));assert.equal(url.origin,'https://www.openstreetmap.org');
  assert.equal(url.searchParams.get('mlat'),'35.689200');assert.equal(url.searchParams.get('mlon'),'51.389000');
});
test('OpenStreetMap is the sole active provider; saved coordinates are never invented',()=>{
  const component=source('shared/iran-map.ts');
  assert.match(component,/this\.mode\.set\('osm'\)/);
  assert.doesNotMatch(component,/neshan|local-config\.json|fetch\(/i);
  assert.deepEqual(storedBusinessPoint(35.6892,51.389),{lat:35.6892,lng:51.389});
  for(const [lat,lng] of [[null,null],[35,null],['35.6892',51.389],[0,0],[NaN,51],[91,51]]) assert.equal(storedBusinessPoint(lat,lng),null);
});
test('customer and provider use the shared Iran map instead of the old illustration',()=>{
  const detail=source('customer/ui/customer-business.html'),setup=source('provider/ui/preview-setup.html'),code=source('provider/ui/preview-setup.ts');
  assert.match(source('customer/ui/customer-connected.html'),/businessLocation\(\);as location\)\{<pertime-iran-map/);
  assert.match(detail,/<pertime-iran-map[^>]*\[location\]="b\.location"/);assert.doesNotMatch(detail,/map-preview\.webp/);
  assert.match(setup,/\[editable\]="true"/);assert.match(setup,/\(locationChange\)="selectedLocation\.set\(\$event\)"/);
  assert.match(code,/businessLocationDraft\.set\(this\.selectedLocation\(\)\)/);
  const config=readFileSync(new URL('../ngsw-config.json',import.meta.url),'utf8');assert.doesNotMatch(config,/tile\.openstreetmap\.org|maps\/vendor|local-config\.json/);
});

test('OTP screen uses approved four digits and one-minute resend', async () => {
  const { readFile } = await import('node:fs/promises');
  const source = await readFile(new URL('../src/features/access/ui/access-preview.ts', import.meta.url), 'utf8');
  const template = await readFile(new URL('../src/features/access/ui/access-preview.html', import.meta.url), 'utf8');
  const api = await readFile(new URL('../src/features/access/infrastructure/http-identity.ts', import.meta.url), 'utf8');
  assert.match(source, /const codeLength = 4;/);
  assert.match(source, /const resendDelaySeconds = 60;/);
  assert.match(template, /کد ۴ رقمی/);
  assert.match(api, /\/otp\/verify/);
  assert.doesNotMatch(api, /localStorage\.|sessionStorage\./);
});

test('customer check-in QR image round-trips the opaque synthetic payload locally', async () => {
  const {createRequire}=await import('node:module');
  const require=createRequire(import.meta.url);
  const QRCode=require('qrcode'), ZXing=require('@zxing/library'), {PNG}=require('pngjs');
  const payload='pertime:v1:'+'Q'.repeat(43);
  const image=await QRCode.toDataURL(payload,{width:280,margin:2,errorCorrectionLevel:'M'});
  const png=PNG.sync.read(Buffer.from(image.split(',')[1],'base64'));
  const gray=new Uint8ClampedArray(png.width*png.height);
  for(let i=0;i<gray.length;i++)gray[i]=png.data[i*4];
  const decoded=new ZXing.QRCodeReader().decode(new ZXing.BinaryBitmap(new ZXing.HybridBinarizer(new ZXing.RGBLuminanceSource(gray,png.width,png.height))));
  assert.equal(decoded.getText(),payload);
});

import { safeCsvCell } from '../src/features/admin/csv-export.ts';
test('admin CSV user input cannot start a spreadsheet formula after whitespace or format characters',()=>{
  for(const raw of ['=1+1',' +1','\t=1','\uFEFF@SUM(1)','\u200B-1','＝1+1','\rtext','\ntext'])assert.equal(safeCsvCell(raw),'"\''+raw+'"');
  assert.equal(safeCsvCell('نام "نمونه", شهر'),'"نام ""نمونه"", شهر"');
  assert.equal(safeCsvCell('متن\nسطر دوم'),'"متن\nسطر دوم"');
  assert.equal(safeCsvCell(null),'""');
});

test('portal skips the splash and only exposes server-authorized test sign-in', async () => {
  const { readFile } = await import('node:fs/promises');
  const main=await readFile(new URL('../src/main.ts',import.meta.url),'utf8');
  const page=await readFile(new URL('../src/features/access/ui/access-preview.html',import.meta.url),'utf8');
  const source=await readFile(new URL('../src/features/access/ui/access-preview.ts',import.meta.url),'utf8');
  const api=await readFile(new URL('../src/features/access/infrastructure/http-identity.ts',import.meta.url),'utf8');
  const styles=await readFile(new URL('../src/styles.scss',import.meta.url),'utf8');
  assert.match(main,/routerLink="\/customer\/login"/);
  assert.match(main,/routerLink="\/provider\/login"/);
  assert.match(main,/routerLink="\/admin\/login"/);
  assert.doesNotMatch(main,/screen === 'splash'|\['splash'/);
  assert.match(page,/mode\(\)\?\.adminPasswordEnabled/);
  assert.match(page,/type="password"/);
  assert.doesNotMatch(page,/ورود به محیط توسعه/);
  assert.match(source,/this\.mode\(\)\?\.testAuthentication === true/);
  assert.match(source,/this\.identity\.takeTestCode\(this\.role\)/);
  const session=await readFile(new URL('../src/features/access/application/identity-session.ts',import.meta.url),'utf8');
  assert.match(session,/isolatedOtpAutofill\(testAuthentication, result\.testCode\)/);
  assert.match(session,/this\.pendingTestCode\s*=\s*'';/);
  assert.doesNotMatch(session,/localStorage\.|sessionStorage\./);
  assert.doesNotMatch(api,/localStorage\.|sessionStorage\./);
  assert.match(api,/\/access-mode/);
  assert.match(api,/\/admin\/login/);
  assert.doesNotMatch(api,/localStorage\.|sessionStorage\./);
  assert.match(styles,/--pertime-font-family: 'Vazirmatn', Tahoma, sans-serif;/);
});

import {persianTime,tehranClock,startTimes,endTimes,suggestedEnd,validTimeRange} from '../src/features/shared/domain/persian-time-model.ts';
test('Persian hours distinguish morning, noon, afternoon and night without AM PM',()=>{
  assert.equal(persianTime('10:00'),'۱۰:۰۰ صبح');
  assert.equal(persianTime('12:15'),'۱۲:۱۵ ظهر');
  assert.equal(persianTime('15:05'),'۳:۰۵ بعدازظهر');
  assert.equal(persianTime('19:30'),'۷:۳۰ شب');
  assert.equal(persianTime('00:00'),'۱۲:۰۰ نیمه‌شب');
});
test('booking availability defaults and slot choices never cross occupied gaps or shift boundaries',()=>{
  const free=[{start:'10:00',end:'11:00'},{start:'11:30',end:'12:10'},{start:'15:13',end:'15:16'}];
  assert.deepEqual(startTimes(free),['10:00','10:15','10:30','10:45','11:30','11:45','12:00','15:13','15:15']);
  assert.deepEqual(endTimes(free,'10:45'),['11:00']);
  assert.equal(suggestedEnd(free,'10:00'),'10:30');
  assert.equal(suggestedEnd(free,'15:13'),'15:16');
  assert.equal(validTimeRange(free,'10:45','11:30'),false);
  assert.equal(validTimeRange(free,'10:45','11:00'),true);
  assert.ok(startTimes(free,'11:34').includes('11:34'));
  assert.ok(endTimes(free,'11:34','11:53').includes('11:53'));
});
test('booking date and minute use Tehran even across a UTC day boundary',()=>{
  assert.deepEqual(tehranClock(new Date('2026-12-21T21:15:00Z')),{date:'2026-12-22',minute:45});
});

import {guideSteps,guideDismissKey,guideProgress,guideAccountKey} from '../src/features/shared/role-guide-model.ts';
test('guide steps cover real role-scoped routes in workflow order and role preferences never contain account data',()=>{
  assert.deepEqual(guideSteps('customer').map(s=>s.route),['/customer/relationships','/customer/businesses','/customer/booking','/customer/check-in','/customer/notifications']);
  assert.deepEqual(guideSteps('provider').map(s=>s.route),['/provider/setup','/provider/category','/provider/services','/provider/schedule','/provider/relationships','/provider/requests']);
  assert.equal(guideDismissKey('customer'),'pertime.guide.v1.customer');
  assert.equal(guideDismissKey('provider'),'pertime.guide.v1.provider');
  for(const role of ['customer','provider']){
    const steps=guideSteps(role);
    assert.ok(steps.every(s=>s.title&&s.description&&s.action&&s.tip&&s.route.startsWith('/'+role+'/')));
    assert.equal(guideProgress(steps.length-1,steps.length),100);
  }
  assert.equal(guideProgress(-2,5),20);assert.equal(guideProgress(99,5),100);assert.equal(guideProgress(0,0),0);
});

import { exploreCursor, mergeExploreBusinesses } from '../src/features/customer/domain/explore-model.ts';
import { explorePath } from '../src/features/customer/infrastructure/explore-path.ts';
test('explore accumulates unique member-first pages and uses the actual final row cursor',()=>{
 const first=[{id:'m',isMember:true},{id:'a',isMember:false}];
 const second=[{id:'a',isMember:true},{id:'b',isMember:false}];
 assert.deepEqual(mergeExploreBusinesses(first,second).map(r=>[r.id,r.isMember]),[['m',true],['a',true],['b',false]]);
 assert.deepEqual(exploreCursor({items:second,hasMore:true,categories:[]}),{id:'b',isMember:false});
 assert.equal(exploreCursor({items:[],hasMore:false,categories:[]}),null);
 const url=new URL(explorePath(' كراج ','7',true,{id:5,isMember:false}), 'https://localhost');
 assert.equal(url.pathname,'/customer/explore');
 assert.equal(url.searchParams.get('query'),'كراج');assert.equal(url.searchParams.get('category'),'7');
 assert.equal(url.searchParams.get('afterId'),'5');assert.equal(url.searchParams.get('afterMember'),'false');
 assert.equal(url.searchParams.get('savedOnly'),'true');assert.equal(url.searchParams.get('size'),'12');
});
test('explore skeleton, accessible fallback, and member-only controls are present in actual template',()=>{
 const template=source('customer/ui/customer-explore.html');
 assert.match(template,/@if\(loading\(\)\)/);assert.match(template,/explore-skeleton/);
 assert.match(template,/#sentinel/);assert.match(template,/\(click\)="loadMore\(\)"/);
 assert.match(template,/@if\(b\.isMember\)/);assert.match(template,/membershipStatus\(b\)/);assert.match(template,/customer\/business-profile/);
 const component=source('customer/ui/customer-explore.ts');
 assert.match(component,/IntersectionObserver/);assert.match(component,/generation!==this\.generation/);
});

import { validInviteCode } from '../src/features/relationships/domain/membership-invite-model.ts';
test('membership QR is opaque, distinct from check-in, and round-trips through the decoder', async () => {
  const {createRequire}=await import('node:module');const require=createRequire(import.meta.url);
  const QRCode=require('qrcode'),ZXing=require('@zxing/library'),{PNG}=require('pngjs');
  const payload='pertime:invite:v1:'+'Q'.repeat(43);
  assert.equal(validInviteCode(payload),true);
  for(const invalid of ['pertime:v1:'+'Q'.repeat(43),payload+'A',payload+'\n','https://example.test/',payload.slice(0,-1)+'!',''])assert.equal(validInviteCode(invalid),false);
  const image=await QRCode.toDataURL(payload,{width:280,margin:2,errorCorrectionLevel:'M'});
  const png=PNG.sync.read(Buffer.from(image.split(',')[1],'base64'));
  const gray=new Uint8ClampedArray(png.width*png.height);for(let i=0;i<gray.length;i++)gray[i]=png.data[i*4];
  const decoded=new ZXing.QRCodeReader().decode(new ZXing.BinaryBitmap(new ZXing.HybridBinarizer(new ZXing.RGBLuminanceSource(gray,png.width,png.height))));
  assert.equal(decoded.getText(),payload);
});

import { isolatedOtpAutofill } from '../src/features/access/domain/otp-autofill.ts';
test('only an isolated sign-in can autofill an exact four-digit server code', () => {
  assert.equal(isolatedOtpAutofill(true, '0042'), '0042');
  assert.equal(isolatedOtpAutofill(false, '0042'), '');
  for (const invalid of [undefined, null, 42, '', '123', '12345', '۱۲۳۴', '12 3', '0042\n']) {
    assert.equal(isolatedOtpAutofill(true, invalid), '');
  }
});
test('default Debug launch profiles explicitly opt into local OTP without Kavenegar', async () => {
  const { readFile } = await import('node:fs/promises');
  const launch = JSON.parse(await readFile(new URL('../../backend/src/Hosts/PerTime.Api/Properties/launchSettings.json', import.meta.url), 'utf8'));
  for (const profile of Object.values(launch.profiles)) {
    assert.equal(profile.environmentVariables.ASPNETCORE_ENVIRONMENT, 'Development');
    assert.equal(profile.environmentVariables.LocalAcceptance__Enabled, 'true');
    assert.equal(profile.environmentVariables.LocalAcceptance__TestOtpEnabled, 'true');
    assert.equal(profile.environmentVariables.Kavenegar__OtpEnabled, 'false');
    assert.equal(profile.applicationUrl, 'https://localhost:8443');
  }
  assert.equal(launch.profiles['PerTime.Api'].environmentVariables.LocalAcceptance__Provider, 'SQLite');
});

test('guide impressions are isolated per account and role without persisting raw identity',async()=>{
  const first=await guideAccountKey('provider','synthetic-account-a');
  assert.match(first,/^pertime\.guide\.v2\.provider\.[0-9a-f]{64}$/);
  assert.equal(first,await guideAccountKey('provider','synthetic-account-a'));
  assert.notEqual(first,await guideAccountKey('provider','synthetic-account-b'));
  assert.notEqual(first,await guideAccountKey('customer','synthetic-account-a'));
  assert.ok(!first.includes('synthetic-account-a'));
  const code=source('shared/ui/role-guide.ts');
  assert.match(code,/this\.markSeen\(\);\s*this\.opened\.set\(true\)/);
  assert.doesNotMatch(code,/removeItem\(key\)/);
});
test('provider category selection shows persisted activity and uses a modal for changes',()=>{
  const form=source('provider/ui/preview-setup.html');
  assert.match(form,/\[attr\.aria-pressed\]="serverCategory\(\)===c\.id"/);
  assert.match(form,/<pertime-preview-dialog heading="تغییر فعالیت کسب‌وکار"/);
  assert.match(form,/conflictingServices\(\)\.length>0/);
  const routes=source('design-preview/design-preview.ts');
  assert.doesNotMatch(routes,/setup:'\/provider\/onboarding'/);
  assert.match(routes,/category:'\/provider\/profile'/);
});
