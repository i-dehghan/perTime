"""Exercise actual SQLite photo authorization, normalization and presence (local fixture accounts only)."""
import http.cookiejar
import json
from pathlib import Path
import ssl
import sys
import urllib.error
import urllib.parse
import urllib.request

base = sys.argv[1].rstrip('/')
address = urllib.parse.urlsplit(base)
assert address.scheme == 'https' and address.hostname in ('localhost','127.0.0.1')
asset = Path(__file__).resolve().parents[1] / 'src/BuildingBlocks/PerTime.LocalWorkspace/Fixtures/LocalPhotos/auto-maintenance.jpg'
fixture = asset.read_bytes()
api = base + '/api/v1'
def opener():
    return urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()), urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def call(client,path,role=None,body=None,status=200,content_type='application/json',write=True,method=None):
    headers = {'Content-Type':content_type}
    if role: headers['X-PerTime-Panel'] = role
    if write: headers.update({'X-PerTime-Identity':'1','X-PerTime-Workspace':'1'})
    req = urllib.request.Request(api+path,data=json.dumps(body).encode() if isinstance(body,dict) else body,headers=headers,method=method)
    try: response=client.open(req,timeout=30)
    except urllib.error.HTTPError as error: response=error
    with response:
        data=response.read()
        assert response.status==status,(path,response.status,status)
        return data,response.headers

def value(client,path,role):
    return json.loads(call(client,path,role)[0])

def login(client,role,mobile):
    code=json.loads(call(client,'/identity/otp/request',role,{'mobile':mobile,'role':role})[0])
    call(client,'/identity/otp/verify',role,{'mobile':mobile,'role':role,'challengeId':code['challengeId'],'code':code['testCode']})

combined=opener()
login(combined,'provider','09000002001')
login(combined,'customer','09000001001')
bid=value(combined,'/workspace/businesses','provider')[0]['id']
provider_path=f'/workspace/provider/businesses/{bid}/photo'
customer_path=f'/workspace/customer/businesses/{bid}/photo'
profile=f'/workspace/businesses/{bid}/profile'
# No cross-origin writes, spoofed content types or foreign ownership.
call(combined,provider_path,'provider',fixture,status=403,content_type='image/jpeg',write=False)
call(combined,provider_path,'provider',b'<svg/>',status=415,content_type='image/svg+xml')
call(combined,provider_path,'provider',b'invalid JPEG raster',status=400,content_type='image/jpeg')
other_provider=opener()
login(other_provider,'provider','09000002002')
call(other_provider,provider_path,'provider',fixture,status=404,content_type='image/jpeg')
call(other_provider,provider_path,status=404)
call(combined,provider_path,'customer',fixture,status=403,content_type='image/jpeg')
call(combined,provider_path,'provider',fixture+b'UNTRUSTED_TRAILER',status=204,content_type='image/jpeg')
# Image elements cannot send a role header. Both cookies must work, but only route-specific authorization.
owner_bytes,owner_headers=call(combined,provider_path)
customer_bytes,customer_headers=call(combined,customer_path)
assert owner_bytes==customer_bytes and owner_bytes.startswith(b'\xff\xd8\xff') and owner_bytes.endswith(b'\xff\xd9') and b'UNTRUSTED_TRAILER' not in owner_bytes
for headers in (owner_headers,customer_headers):
    assert headers.get_content_type()=='image/jpeg'
    assert 'no-store' in headers['Cache-Control'] and headers['X-Content-Type-Options']=='nosniff' and headers['Cross-Origin-Resource-Policy']=='same-origin'
assert value(combined,profile,'provider')['hasPhoto'] is True
assert next(b for b in value(combined,'/workspace/customer/businesses','customer')['businesses'] if b['id']==bid)['hasPhoto'] is True
call(combined,customer_path,'provider',status=403)
call(combined,provider_path,'customer',status=403)
call(opener(),customer_path,status=401)
# A customer whose relationship was revoked by sqlite-consent-api.py never gets a photo.
revoked=opener()
login(revoked,'customer','09000001977')
call(revoked,customer_path,status=404)
call(combined,provider_path,'provider',b'invalid JPEG raster',status=400,content_type='image/jpeg')
assert call(combined,provider_path)[0]==owner_bytes
# Only an authenticated owner with the mutation header can remove the photo.
call(combined,provider_path,'provider',status=403,write=False,method='DELETE')
call(other_provider,provider_path,'provider',status=404,method='DELETE')
call(combined,provider_path,'customer',status=403,method='DELETE')
assert call(combined,provider_path)[0]==owner_bytes
call(combined,provider_path,'provider',status=204,method='DELETE')
call(combined,provider_path,'provider',status=204,method='DELETE')
call(combined,provider_path,status=404)
call(combined,customer_path,status=404)
assert value(combined,profile,'provider')['hasPhoto'] is False
assert next(b for b in value(combined,'/workspace/customer/businesses','customer')['businesses'] if b['id']==bid)['hasPhoto'] is False
# Restore the synthetic fixture for later photo/card regression.
call(combined,provider_path,'provider',fixture,status=204,content_type='image/jpeg')
assert value(combined,profile,'provider')['hasPhoto'] is True
print('SQLite photos: real JPEG upload and normalized bytes, same browser independent role cookies, ownership/consent, and invalid replacement preservation passed.')
