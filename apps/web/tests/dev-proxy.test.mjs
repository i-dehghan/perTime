import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

const require = createRequire(import.meta.url);
const file = require.resolve('../proxy.conf.cjs');
function configuration(value) {
  const previous = process.env.PERTIME_API_TARGET;
  try {
    if (value === undefined) delete process.env.PERTIME_API_TARGET;
    else process.env.PERTIME_API_TARGET = value;
    delete require.cache[file];
    return require(file);
  } finally {
    if (previous === undefined) delete process.env.PERTIME_API_TARGET;
    else process.env.PERTIME_API_TARGET = previous;
    delete require.cache[file];
  }
}

test('dev proxy defaults to the real local acceptance API and preserves origin', () => {
  const proxy = configuration(undefined);
  assert.deepEqual(proxy['/api/**'], {target:'https://127.0.0.1:8443', changeOrigin:false, secure:false, ws:true});
  assert.deepEqual(proxy['/health/**'], {target:'https://127.0.0.1:8443', changeOrigin:false, secure:false});
  const workspace = JSON.parse(readFileSync(new URL('../angular.json', import.meta.url), 'utf8'));
  const serve = workspace.projects.admin.architect.serve.options;
  assert.equal(serve.ssl, true);
  assert.equal(serve.proxyConfig, 'proxy.conf.cjs');
});

test('alternate backend port is configurable and remote TLS stays verified', () => {
  assert.equal(configuration('https://localhost:7443')['/api/**'].target,'https://localhost:7443');
  assert.equal(configuration('https://api.example.invalid')['/api/**'].secure,true);
  for (const invalid of ['https://localhost:8443/api','https://user:pass@localhost:8443','http://api.example.invalid','https://localhost:8443/?x=1']) {
    assert.throws(() => configuration(invalid), /PERTIME_API_TARGET/);
  }
});
