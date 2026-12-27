import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
const json = path => JSON.parse(readFileSync(new URL(path, import.meta.url), 'utf8'));
const source = path => readFileSync(new URL(path, import.meta.url), 'utf8');
test('separate Angular projects use their own entrypoints, output and install identity', () => {
  const workspace = json('../angular.json');
  const packageJson=json('../package.json');
  assert.equal(packageJson.scripts.build,'ng build admin');
  assert.equal(packageJson.scripts.start,'ng serve admin');
  for(const role of ['customer','provider','admin']){
    const project=workspace.projects[role+'-panel'];
    assert.equal(project.architect.build.options.browser,'src/main.'+role+'.ts');
    assert.equal(project.architect.build.options.outputPath,'dist/'+role+'-panel');
    assert.equal(project.architect.serve.options.ssl,true);
    const entry=source('../src/main.'+role+'.ts');
    assert.match(entry,new RegExp("from './panels/"+role+"-routes'"));
    assert.match(entry,new RegExp("], '"+role+"'\\);"));
    for(const other of ['customer','provider','admin'].filter(r=>r!==role)){
      assert.doesNotMatch(entry,new RegExp(other+'Routes|/'+other+'-routes'));
    }
    const manifest=json('../src/panels/'+role+'/manifest.webmanifest');
    assert.equal(manifest.id,'./?panel='+role);
    assert.ok(manifest.start_url.startsWith('./#/'+role));
    assert.deepEqual(manifest.shortcuts.map(s=>s.url),['./#/'+role]);
  }
});
test('separate edge is TLS verified, role pinned, origin constrained and WebSocket ready',()=>{
  const edge=source('../../../infrastructure/panels/panel.conf.template');
  assert.match(edge,/proxy_ssl_verify on;/);
  assert.match(edge,/proxy_set_header X-PerTime-Panel "\$\{PERTIME_PANEL\}";/);
  assert.match(edge,/proxy_set_header X-Forwarded-For \$remote_addr;/);
  assert.match(edge,/proxy_set_header Upgrade \$http_upgrade;/);
  assert.match(edge,/~\^\/api\/v1\/realtime\/\$\{PERTIME_PANEL\}/);
  assert.match(edge,/if \(\$pertime_origin_allowed = 0\) \{ return 403;/);
  assert.doesNotMatch(edge,/proxy_cookie_domain|Access-Control-Allow-Origin/);
});
