import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync,readdirSync,existsSync } from 'node:fs';
import { resolve,relative,dirname,sep } from 'node:path';
import { fileURLToPath,pathToFileURL } from 'node:url';
import { registerHooks } from 'node:module';
import ts from 'typescript';

const src=fileURLToPath(new URL('../src/',import.meta.url));
const root=resolve(src,'..');
const clean=p=>relative(src,p).split(sep).join('/');
const walk=dir=>readdirSync(dir,{withFileTypes:true}).flatMap(d=>d.isDirectory()?walk(resolve(dir,d.name)):d.name.endsWith('.ts')?[resolve(dir,d.name)]:[]);
const config=ts.readConfigFile(resolve(root,'tsconfig.json'),ts.sys.readFile);
const compiler=ts.parseJsonConfigFileContent(config.config,ts.sys,root).options;
const modules=new Map();
for(const file of walk(src)){
  const source=ts.createSourceFile(file,readFileSync(file,'utf8'),ts.ScriptTarget.Latest,true);
  const imports=[];
  function visit(n){
    if((ts.isImportDeclaration(n)||ts.isExportDeclaration(n))&&n.moduleSpecifier&&ts.isStringLiteral(n.moduleSpecifier))imports.push({name:n.moduleSpecifier.text,node:n});
    if(ts.isImportEqualsDeclaration(n)&&ts.isExternalModuleReference(n.moduleReference)&&ts.isStringLiteral(n.moduleReference.expression))imports.push({name:n.moduleReference.expression.text,node:n});
    if(ts.isCallExpression(n)&&n.expression.kind===ts.SyntaxKind.ImportKeyword&&n.arguments.length===1&&ts.isStringLiteral(n.arguments[0]))imports.push({name:n.arguments[0].text,node:n});
    ts.forEachChild(n,visit);
  }
  visit(source);
  modules.set(file,{source,imports:imports.map(i=>({...i,target:ts.resolveModuleName(i.name,file,compiler,ts.sys).resolvedModule?.resolvedFileName}))});
}
test('domain and application graph cannot import Angular, browser IO, infrastructure or presentation (even via path aliases)',()=>{
  let pure=0;
  for(const [file,{source,imports}] of modules){
    const path=clean(file),domain=path.includes('/domain/'),application=path.includes('/application/');
    if(!domain&&!application)continue;
    pure++;
    for(const entry of imports){
      const target=entry.target&&clean(entry.target);
      assert.ok(target&&(target.includes('/domain/')||(!domain&&target.includes('/application/'))),path+' -> '+entry.name+' -> '+target);
    }
    function visit(n){
      if(ts.isIdentifier(n)&&['window','document','localStorage','sessionStorage','navigator','fetch','XMLHttpRequest','WebSocket','HttpClient'].includes(n.text)){
        // Names inside property declarations are not executable browser accesses.
        if(!ts.isPropertySignature(n.parent)&&!ts.isPropertyDeclaration(n.parent))assert.fail(path+' has browser IO '+n.text);
      }
      ts.forEachChild(n,visit);
    }
    visit(source);
  }
  assert.ok(pure>=26,'Guard all migrated application/domain slices');
});
test('all four production entrypoint graphs avoid legacy design demos and raw HTTP in UI',()=>{
  const seen=new Set(),pending=['main.ts','main.customer.ts','main.provider.ts','main.admin.ts'].map(p=>resolve(src,p));
  while(pending.length){
    const file=pending.pop();if(seen.has(file))continue;seen.add(file);
    const path=clean(file),data=modules.get(file);if(!data)continue;
    assert.ok(!path.includes('/legacy/'),'Routed legacy design component '+path);
    for(const {name,target,node} of data.imports){
      const imported=target&&clean(target);
      if(!path.includes('/infrastructure/')){
        assert.ok(!imported||!/(\/workspace-api|\/operations-api)\.ts$/.test(imported),path+' directly imports transport '+imported);
        if(name==='@angular/common/http'){
          const allowed=path==='panels/panel-bootstrap.ts'?['HttpErrorResponse','HttpInterceptorFn','provideHttpClient','withInterceptors']:['HttpErrorResponse'];
          const clause=node.importClause;
          assert.ok(!clause?.name&&clause?.namedBindings&&ts.isNamedImports(clause.namedBindings),path);
          for(const element of clause.namedBindings.elements)assert.ok(allowed.includes((element.propertyName??element.name).text),path+' raw HTTP '+element.name.text);
        }
      }
      if(target&&modules.has(target))pending.push(target);
    }
  }
  assert.ok(seen.size>80,'Graph must traverse actual lazy route imports');
  for(const context of ['access','admin','bookings','commerce','customer','notifications','provider','relationships','support'])assert.ok([...seen].some(p=>clean(p).startsWith('features/'+context+'/application/')),context+' application not used');
});

// Browser builds resolve extensionless TS imports; Node's native type stripping
// does not. This test-only resolution hook mirrors the workspace's resolver.
const hook=registerHooks({resolve(specifier,context,nextResolve){
 if(specifier.startsWith('.')&&context.parentURL?.startsWith('file:')&&!specifier.endsWith('.ts')){
   const candidate=new URL(specifier+'.ts',context.parentURL);
   if(existsSync(candidate))return nextResolve(candidate.href,context);
 }
 return nextResolve(specifier,context);
}});
const { BookingUseCases }=await import('../src/features/bookings/application/booking-use-cases.ts');
const { scheduledSlots,selectableSlot }=await import('../src/features/bookings/domain/booking.ts');
const { CustomerUseCases }=await import('../src/features/customer/application/customer-use-cases.ts');
const { ProviderUseCases }=await import('../src/features/provider/application/provider-use-cases.ts');
const { AdminUseCases }=await import('../src/features/admin/application/admin-use-cases.ts');
const { IdentitySession }=await import('../src/features/access/application/identity-session.ts');
const { InboxUseCases }=await import('../src/features/notifications/application/notification-use-cases.ts');
const { reminderPreference }=await import('../src/features/notifications/domain/notices.ts');
const { CommerceUseCases }=await import('../src/features/commerce/application/commerce-use-cases.ts');
const { positiveRial }=await import('../src/features/commerce/domain/commerce.ts');
const { RelationshipUseCases }=await import('../src/features/relationships/application/relationship-use-cases.ts');
hook.deregister();

test('booking application preserves authorized business scope, exact availability and committed command without generic paths',async()=>{
 const calls=[],businesses=[{id:7,name:'A'},{id:8,name:'B'}];
 const options={services:[{id:1,name:'service',durationMinutes:30}],schedule:{days:Array.from({length:7},()=>({enabled:true,start:'10:00',end:'11:00',second:false,start2:'',end2:''})),holidays:[],slotMinutes:30}};
 const port={isLocal:async()=>true,localProviderSelection:()=>8,listBusinesses:async()=>businesses,readBookings:async(...a)=>{calls.push(a);return [];},readOptions:async(local,id)=>{calls.push([local,id]);return options;},availability:async(...a)=>{calls.push(a);return [{start:'10:30',end:'11:00'}];},execute:async(...a)=>calls.push(a)};
 const use=new BookingUseCases(port);assert.equal((await use.open('provider',null,null)).businessId,8);
 assert.equal((await use.open('customer',null,'99')).businessId,null);
 assert.equal((await use.refresh(true,'customer',businesses,7)).options,options);
 const available=await use.getAvailability(true,7,'2026-12-29','1',null);
 const command={kind:'create',businessId:7,slot:{date:'2026-12-29',serviceId:1,...available[0]}};
 await use.commit(true,command);assert.deepEqual(calls.at(-1),[true,command]);
 const now={date:'2026-12-28',minute:600};
 assert.deepEqual(scheduledSlots('2026-12-29','1',options,now),[{start:'10:00',end:'10:30'},{start:'10:30',end:'11:00'}]);
 assert.equal(selectableSlot('2026-12-29',available[0],now,false,false,true,available,[{id:1,date:'2026-12-29',status:'pending',...available[0]}],null),false);
 assert.equal(selectableSlot('2026-12-29',available[0],now,false,false,true,available,[],null),true);
 assert.equal(selectableSlot('2026-12-29',{start:'10:00',end:'10:30'},now,false,false,true,available,[],null),false);
});
test('customer query preserves server due record while adding only authorized detail history, and rejects repeated cursors',async()=>{
 const rows=[{id:'one',name:'A'}],due={id:'visit',effectiveDue:'2027-01-03',customFields:[],recurringActive:true};
 const requests=[];
 const use=new CustomerUseCases({connectedData:async()=>({businesses:rows,visits:[due]}),details:async(_local,id)=>{requests.push(id);return {schedule:{},services:[],preferences:null,history:[{id:'visit',effectiveDue:'old',customFields:[{label:'X',value:'Y'}]}]};},explore:async()=>({items:[{id:1,isMember:true}],hasMore:true,categories:[]})});
 assert.equal((await use.load(false,'foreign')).details,null);assert.deepEqual(requests,[]);
 assert.deepEqual((await use.load(false,'one')).data.visits,[{...due,customFields:[{label:'X',value:'Y'}]}]);
 await assert.rejects(use.explore(true,'','',false,{id:'1',isMember:true}),/continuation/);
});
test('provider application respects scoped selection and inherited field isolation',async()=>{
 const calls=[];const use=new ProviderUseCases({status:async()=>({workspace:false}),requireProvider:async()=>calls.push('role'),businesses:async()=>[{id:'A',name:'A'},{id:'B',name:'B'}],rememberedBusiness:()=> 'A',categories:async()=>[],serviceFields:async()=>[{id:'own'}],inheritedFields:async()=>[{categoryId:7},{categoryId:8}]});
 const view=await use.open('foreign',null,true);assert.equal(view.selected,null);assert.deepEqual(calls,['role']);
 const fields=await use.fields(false,'A',{id:'S',categoryId:7});assert.deepEqual(fields.inherited,[{categoryId:7}]);
});
test('admin view dispatch rejects unsupported screens and does not request local financial data',async()=>{
 const calls=[];const use=new AdminUseCases({report:async(...a)=>{calls.push(a);return {page:2};},summary:async()=>({customers:2}),categories:async()=>[{id:1}],fields:async()=>[{id:2}]});
 assert.deepEqual(await use.read(false,true,'financial-report',30,2),{kind:'none'});assert.deepEqual(calls,[]);
 assert.deepEqual(await use.read(true,false,'financial-report',30,2),{kind:'report',financial:{page:2}});assert.deepEqual(calls,[[30,2]]);
 assert.deepEqual(await use.read(true,false,'fields',30,1),{kind:'catalog',categories:[{id:1}],fields:[{id:2}]});
 await assert.rejects(use.read(true,false,'unknown',30,1),/Unsupported/);
});
test('OTP application confirms role-bound challenge and only consumes authorized test code once',async()=>{
 const calls=[];const session=new IdentitySession({request:async()=>({challengeId:'synthetic',resendSeconds:60,expiresSeconds:300,testCode:'0123'}),verify:async(input,registration)=>{calls.push([input,registration]);return {accountId:'A',role:input.role};},logout:async()=>{}},()=>1000);
 await session.request('09000001001','customer',undefined,false);
 assert.equal(session.takeTestCode('customer'),'');
 await session.request('09000001001','provider','Example',true);
 assert.equal(session.pending.resendAt,61000);assert.equal(session.takeTestCode('customer'),'');assert.equal(session.takeTestCode('provider'),'0123');assert.equal(session.takeTestCode('provider'),'');
 await assert.rejects(session.verify('0123','customer'),/matching challenge/);await session.verify('0123','provider');assert.equal(session.pending,null);assert.equal(calls[0][1],true);
});
test('notification preference guards and durable reload after command',async()=>{
 assert.deepEqual(reminderPreference(false,3,'days',true,true),{enabled:false,amount:3,unit:'days',smsEnabled:false,pushEnabled:false});
 assert.throws(()=>reminderPreference(true,31,'days',true,true),RangeError);
 const calls=[];const use=new InboxUseCases({execute:async(...a)=>calls.push(a),read:async(...a)=>{calls.push(a);return ['committed'];}});
 await assert.rejects(use.commit(false,'customer',{kind:'simulate'}));
 await assert.rejects(use.commit(true,'provider',{kind:'preferences',value:{days:3,enabled:true}}));
 assert.deepEqual(await use.commit(true,'customer',{kind:'mark-read',id:7}),['committed']);assert.deepEqual(calls.at(-1),[true,'customer']);
});
test('commerce rejects invalid amount and foreign checkout result without exposing money movement',async()=>{
 assert.equal(positiveRial('۱۲۳'),'123');assert.equal(positiveRial('9223372036854775808'),null);assert.equal(positiveRial('0'),null);
 const calls=[];const use=new CommerceUseCases({requireRole:async()=>{},plans:async()=>[],businesses:async()=>[{id:'B'}],paymentCapabilities:async()=>({sandboxEnabled:true}),checkout:async()=>({businessId:'other',purpose:'wallet'}),startCheckout:async(...args)=>{calls.push(args);return {intentId:'synthetic'};}});
 assert.equal((await use.open('provider',null,true)).business,'B');
 assert.equal(await use.returned('I','B','wallet'),null);
 assert.throws(()=>use.startCheckout('B',{purpose:'wallet',amountRial:'0',requestId:'A'}),/Invalid/);
 assert.equal((await use.startCheckout('B',{purpose:'wallet',amountRial:'100',requestId:'A'})).intentId,'synthetic');assert.equal(calls.length,1);
});
test('relationship invitation validation is independent of QR rendering and no scan grants membership',async()=>{
 const code='pertime:invite:v1:'+'Q'.repeat(43),calls=[];
 const use=new RelationshipUseCases({issueInvitation:async()=>({code,expiresUtc:'2027-01-01T10:00:00Z'}),redeemInvitation:async(...a)=>calls.push(a)});
 assert.equal((await use.issueInvitation(true,'B')).code,code);
 assert.throws(()=>use.redeemInvitation(true,'invalid'),/Invalid invitation/);
 await use.redeemInvitation(true,code);assert.deepEqual(calls,[[true,code]]);
});

import {membershipStatus} from '../src/features/customer/domain/explore-model.ts';
test('membership state distinguishes customer requests and provider invitations',()=>{
 assert.equal(membershipStatus({isMember:false,membershipState:'pending',direction:'customer'}),'در انتظار تأیید کسب‌وکار');
 assert.equal(membershipStatus({isMember:false,membershipState:'pending',direction:'provider'}),'در انتظار تأیید شما');
 assert.equal(membershipStatus({isMember:true,membershipState:'granted'}),'عضو هستید');
});

test('membership use case validates identifier and dispatches exact role-specific relationship intent',async()=>{
 const requests=[];
 const use=new RelationshipUseCases({requestByCustomer:async(...a)=>requests.push(['request',...a]),providerDecide:async(...a)=>requests.push(['provider',...a]),decide:async(...a)=>requests.push(['customer',...a])});
 assert.throws(()=>use.requestMembership(true,'0'),/Invalid business/);
 assert.throws(()=>use.decide(true,'provider','1','revoked','2'),/Invalid provider/);
 await use.requestMembership(true,'12');
 await use.decide(true,'provider','1','granted','12');
 await use.decide(true,'customer','1','revoked','');
 assert.deepEqual(requests,[['request',true,'12'],['provider',true,'12','1','granted'],['customer',true,'1','revoked']]);
});
