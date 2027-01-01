/** Disposable, loopback-only presentation/verification. Run on Node 24.
 * No external identities, provider traffic, production data or published secrets. */
import assert from "node:assert/strict";
import { randomBytes, randomUUID } from "node:crypto";
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { spawn, execFileSync } from "node:child_process";
import { once } from "node:events";
const root=resolve(dirname(fileURLToPath(import.meta.url)),"..");
const imbria=resolve(process.argv[2]??join(root,"../IAM"));
const core=resolve(process.argv[3]??join(root,"../CorePlatform"));
const verify=process.argv.includes("--verify");
const load=(repo,path)=>import(pathToFileURL(join(repo,path)).href);
const dotnet=process.env.PERTIME_DOTNET_EXECUTABLE||"dotnet";
const iamCommit="fdcd0224b56b64bd13d8b6f57ad7e69699343b9e", coreCommit="de4abaa6e1c157de78bf49aee2aa768153fe696f";
for(const [repo,commit] of [[imbria,iamCommit],[core,coreCommit]]) {
  assert.equal(execFileSync("git",["-C",repo,"rev-parse","HEAD"],{encoding:"utf8"}).trim(),commit,"Use the tested exact dependency checkout");
  assert.equal(execFileSync("git",["-C",repo,"status","--porcelain","--untracked-files=no"],{encoding:"utf8"}).trim(),"","Dependency tracked worktree must be clean");
}
const temp=mkdtempSync(join(tmpdir(),"pertime-core-sso-"));
const central="http://127.0.0.1:18094", portal="http://127.0.0.1:18095", product="https://localhost:18443";
const org=randomUUID(), subject=randomUUID(), password=randomBytes(24).toString("base64url");
const client="pertime-presentation", coreClient="core-pertime-notification";
const host=join(root,"apps/backend/src/Hosts/PerTime.Api"), dll=join(host,"bin/Debug/net10.0/PerTime.Api.dll");
const web=join(root,"apps/web/dist/admin/browser");
for(const path of [dll,join(web,"index.html"),join(imbria,"apps/api/dist/main.js"),join(core,"dist/apps/admin-portal/server/portal.js"),join(core,"apps/admin-portal/dist/index.html")])assert.ok(existsSync(path),"Build prerequisite missing: "+path);
Object.assign(process.env,{PUBLIC_ORIGIN:central,IAM_TEST_DB:"memory",IAM_SECRETS_FILE:join(temp,"iam-secrets.json"),
  OTP_MODE:"sandbox",EMAIL_MODE:"sandbox",CAPTCHA_MODE:"disabled",NODE_ENV:"test"});
for(const name of ["DATABASE_URL","IMBRIA_REDIS_URL","WCP_CONFIG_EVENT_ROUTES","WCP_CONFIG_EVENT_SECRETS"])delete process.env[name];
let iam, service, server, child, browser;
async function close(){
  await browser?.close().catch(()=>{});
  if(child && child.exitCode===null && child.signalCode===null){child.kill();await Promise.race([once(child,"exit"),new Promise(r=>setTimeout(r,2000))]);}
  if(server){server.closeAllConnections();await new Promise(r=>server.close(r));}
  await service?.close(); await iam?.close();
  rmSync(temp,{recursive:true,force:true}); // only this run's generated isolated fixture
}
try {
  const {provisionSecrets}=await load(imbria,"apps/api/dist/platform/config.js");
  provisionSecrets();
  const {createApp}=await load(imbria,"apps/api/dist/main.js"),
    {Database}=await load(imbria,"apps/api/dist/platform/db.js"),
    {hashPassword}=await load(imbria,"apps/api/dist/identity/service.js"),
    {createClientSecret}=await load(imbria,"apps/api/dist/protocol/client-policy.js");
  iam=await createApp();await iam.listen(18094,"127.0.0.1");
  const db=iam.get(Database);
  await db.query("INSERT INTO organizations(id,slug,name) VALUES($1,'pertime-presentation','PerTime Presentation')",[org]);
  await db.query("INSERT INTO identities(id,email,username,name,password_hash) VALUES($1,'pertime-presenter@example.invalid','pertime-presenter','کاربر ارائه',$2)",[subject,await hashPassword(password)]);
  await db.query("INSERT INTO memberships(organization_id,identity_id) VALUES($1,$2)",[org,subject]);
  async function provision(id,callback,permissions){
    const credential=createClientSecret(id), role=randomUUID();
    await db.query("INSERT INTO applications(id,organization_id,name,redirect_uris,logout_uris,auth_type,client_secret_ciphertext) VALUES($1,$2,$3,$4,'[]','confidential',$5)",
      [id,org,id,JSON.stringify([callback]),credential.ciphertext]);
    await db.query("INSERT INTO roles(id,application_id,name) VALUES($1,$2,'presenter')",[role,id]);
    for(const permission of permissions){
      await db.query("INSERT INTO permissions(application_id,code) VALUES($1,$2)",[id,permission]);
      await db.query("INSERT INTO role_permissions(role_id,application_id,code) VALUES($1,$2,$3)",[role,id,permission]);
    }
    await db.query("INSERT INTO assignments(identity_id,role_id) VALUES($1,$2)",[subject,role]);
    return {clientId:id,clientSecret:credential.secret,role};
  }
  const pt=await provision(client,product+"/api/v1/identity/sso/callback",["pertime.customer","pertime.provider","pertime.admin"]);
  const notification=await provision(coreClient,portal+"/bff/callback",JSON.parse(readFileSync(join(core,"docs/openapi/notification.json"),"utf8"))["x-imbria-permissions"]);
  const {createService}=await load(core,"dist/packages/runtime/src/index.js");
  const {service:notificationService}=await load(core,"dist/services/notification/src/index.js");
  service=await createService(notificationService,{issuer:central+"/oidc",resources:{[coreClient]:org},dataDir:"memory://"});
  await service.listen(0,"127.0.0.1");
  process.chdir(core); // CorePlatform loads its own OpenAPI manifests from its root.
  const {createPortal}=await load(core,"dist/apps/admin-portal/server/portal.js");
  server=createPortal({issuer:central+"/oidc",origin:portal+"/",staticDir:join(core,"apps/admin-portal/dist"),
    tenants:[{id:org,label:"PerTime Presentation",services:{notification:{clientId:coreClient,clientSecret:notification.clientSecret,baseUrl:(await service.getUrl())+"/"}}}]}).listen(18095,"127.0.0.1");
  await once(server,"listening");
  const env={...process.env,ASPNETCORE_ENVIRONMENT:"Development",ASPNETCORE_URLS:product,
    LocalAcceptance__Enabled:"true",LocalAcceptance__Provider:"SQLite",LocalAcceptance__TestOtpEnabled:"false",LocalAcceptance__StateDirectory:join(temp,"pertime-db"),
    LocalSso__Enabled:"true",LocalSso__Issuer:central+"/oidc",LocalSso__Origin:product,
    LocalSso__OrganizationId:org,LocalSso__ClientId:pt.clientId,LocalSso__ClientSecret:pt.clientSecret,
    Kavenegar__OtpEnabled:"false",Kavenegar__ReminderEnabled:"false",Kavenegar__ReconciliationEnabled:"false",WebPush__Enabled:"false",
    Preview__WebRoot:web};
  for(const [i,role,mobile] of [[0,"customer","+989000001001"],[1,"provider","+989000002001"],[2,"admin","+989000009999"]]){
    env["LocalSso__Bindings__"+i+"__Subject"]=subject;env["LocalSso__Bindings__"+i+"__Role"]=role;env["LocalSso__Bindings__"+i+"__FixtureMobile"]=mobile;
  }
  child=spawn(dotnet,[dll],{cwd:host,env,stdio:["ignore","ignore","inherit"]});
  // Playwright is a pinned existing Core dependency. TLS exceptions are confined
  // to the synthetic localhost browser verification, never the API backchannel.
  const {chromium,request}=await load(core,"node_modules/playwright-core/index.mjs");
  const http=await request.newContext({ignoreHTTPSErrors:true});
  for(let i=0;;i++){
    if(child.exitCode!==null || child.signalCode!==null)throw Error("PerTime failed to start (check local HTTPS certificate).");
    if(i===90)throw Error("PerTime readiness timeout");
    try{if((await http.get(product+"/health/ready",{timeout:500})).ok())break;}catch{}
    await new Promise(r=>setTimeout(r,500));
  }
  const mode=await (await http.get(product+"/api/v1/identity/access-mode")).json();
  assert.equal(mode.centralSso,true);assert.equal(mode.testAuthentication,false);assert.equal(mode.adminPasswordEnabled,false);
  for(const path of ["otp/request","otp/verify","admin/login","customer/register","provider/register"]){
    const response=await http.post(product+"/api/v1/identity/"+path,{headers:{"X-PerTime-Identity":"1"},data:{}});
    assert.equal(response.status(),404);
  }
  await http.dispose();
  if(!verify){
    console.log("CorePlatform:",portal,"PerTime:",product);
    console.log("Disposable presentation username: pertime-presenter");
    const credentials=join(temp,"presentation-login.txt");
    writeFileSync(credentials,"Username: pertime-presenter\nPassword: "+password+"\n",{mode:0o600,flag:"wx"});
    console.log("Disposable login details (local file, removed on exit):",credentials);
    console.log("Log in to CorePlatform, then PerTime in the same browser. Press Ctrl+C to stop.");
    await new Promise(r=>{process.once("SIGINT",r);process.once("SIGTERM",r);child.once("exit",r);});
  }else{
    browser=await chromium.launch({executablePath:process.env.PERTIME_BROWSER_EXECUTABLE||undefined,headless:true,args:["--no-sandbox","--disable-dev-shm-usage"]});
    const context=await browser.newContext({ignoreHTTPSErrors:true,viewport:{width:1440,height:950},locale:"fa-IR"}),page=await context.newPage();
    await page.goto(portal);await page.getByRole("link",{name:"ورود با Imbria"}).click();
    await page.getByLabel("نام کاربری، ایمیل یا شماره موبایل").fill("pertime-presenter");
    await page.getByLabel("رمز عبور",{exact:true}).fill(password);
    await page.getByRole("button",{name:"ورود",exact:true}).click();
    await page.getByRole("button",{name:"تأیید و ادامه"}).click();
    await page.waitForURL(portal+"/#/notification");await page.getByRole("heading",{name:"قالب‌ها",exact:true}).waitFor();
    console.log("CorePlatform portal authenticated.");
    const ptPage=await context.newPage();
    let completedCallback;
    ptPage.on("request",r=>{if(r.url().startsWith(product+"/api/v1/identity/sso/callback?"))completedCallback=r.url();});
    const profile=role=>ptPage.evaluate(async role=>{const r=await fetch("/api/v1/identity/me",{headers:{"X-PerTime-Panel":role}});return {status:r.status,...(r.ok?await r.json():{})};},role);
    const login=async(role)=>{
      await ptPage.goto(product+"/#/"+role+"/login");await ptPage.getByRole("button",{name:"ورود با حساب مرکزی"}).click();
      // Same tenant must go directly to consent without a second password.
      const target=product+(role==="admin"?"/#/admin":"/#/"+role+"/home");
      const consent=ptPage.getByRole("button",{name:"تأیید و ادامه"});
      // Imbria may reuse already-approved consent for the same OAuth client.
      const next=await Promise.race([ptPage.waitForURL(target).then(()=>"home"),consent.waitFor({state:"visible"}).then(()=>"consent")]);
      if(next==="consent")await consent.click();
      await ptPage.waitForURL(target);
      assert.equal((await profile(role)).role,role);
      console.log("PerTime central sign-in:",role);
    };
    await login("customer");
    assert.ok(completedCallback,"A real OIDC callback must have occurred");
    const replay=await context.request.get(completedCallback,{maxRedirects:0});
    assert.equal(replay.status(),401,"Consumed callback must not create another session");
    assert.equal((await profile("provider")).status,401);
    await login("provider");
    assert.equal((await profile("customer")).role,"customer");
    assert.notEqual((await profile("customer")).accountId,(await profile("provider")).accountId);
    await login("admin");
    assert.equal((await profile("admin")).role,"admin");
    await db.query("DELETE FROM role_permissions WHERE role_id=$1 AND application_id=$2 AND code='pertime.admin'",[pt.role,client]);
    assert.equal((await profile("admin")).status,401);
    assert.equal((await profile("customer")).status,200);
    const status=await ptPage.evaluate(async()=> (await fetch("/api/v1/identity/logout",{method:"POST",headers:{"X-PerTime-Identity":"1","X-PerTime-Panel":"customer"}})).status);
    assert.equal(status,204);assert.equal((await profile("customer")).status,401);assert.equal((await profile("provider")).status,200);
    const storage=await ptPage.evaluate(()=>[...Object.keys(localStorage),...Object.keys(sessionStorage)]);
    assert.ok(!storage.some(x=>/token|secret|credential/i.test(x)));
    assert.ok(!(await context.cookies(product)).some(x=>!x.httpOnly&&/pertime-local/.test(x.name)));
    const wrong=await context.request.get(product+"/api/v1/identity/sso/callback?state=wrong&code=fake",{maxRedirects:0});
    assert.equal(wrong.status(),401);
    assert.equal(await page.evaluate(async()=> (await fetch("/bff/api/notification/templates")).status),200);
    // Same-tenant user with a central grant but without explicit local binding must not gain a local account.
    const unbound=randomUUID(), unboundPassword=randomBytes(24).toString("base64url");
    await db.query("INSERT INTO identities(id,email,username,name,password_hash) VALUES($1,'unbound@example.invalid','unbound-presenter','Unbound',$2)",[unbound,await hashPassword(unboundPassword)]);
    await db.query("INSERT INTO memberships(organization_id,identity_id) VALUES($1,$2)",[org,unbound]);
    await db.query("INSERT INTO assignments(identity_id,role_id) VALUES($1,$2)",[unbound,pt.role]);
    const other=await browser.newContext({ignoreHTTPSErrors:true}), otherPage=await other.newPage();
    await otherPage.goto(product+"/#/customer/login");await otherPage.getByRole("button",{name:"ورود با حساب مرکزی"}).click();
    await otherPage.getByLabel("نام کاربری، ایمیل یا شماره موبایل").fill("unbound-presenter");
    await otherPage.getByLabel("رمز عبور",{exact:true}).fill(unboundPassword);
    await otherPage.getByRole("button",{name:"ورود",exact:true}).click();
    await otherPage.getByRole("button",{name:"تأیید و ادامه"}).click();
    await otherPage.waitForURL(product+"/#/customer/login?sso=denied");
    assert.equal(await otherPage.evaluate(async()=> (await fetch("/api/v1/identity/me",{headers:{"X-PerTime-Panel":"customer"}})).status),401);
    await other.close();
    console.log("PASS: actual CorePlatform notification portal → same-tenant PerTime SSO, independent role sessions, live central ACL revocation, local logout, callback replay, invalid callback, unbound user and disabled local sign-in.");
  }
}finally{await close();}
