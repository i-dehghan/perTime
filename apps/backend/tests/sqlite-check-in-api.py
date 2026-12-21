"""Actual local SQLite acceptance QR security regression; only disposable synthetic data."""
import concurrent.futures
import datetime
import hashlib
import http.cookiejar
import json
import re
import sqlite3
import ssl
import sys
import time
import tempfile
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

base=sys.argv[1].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
database=Path(sys.argv[2]).resolve()
assert database.is_file() and database.name=='pertime.db' and database.parent.name=='sqlite'
assert database.is_relative_to(Path(tempfile.gettempdir()).resolve()) and database.parent.parent.name.startswith('tmp.')

class Client:
    def __init__(self,role,mobile=None):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if mobile:
            challenge=self.call('/identity/otp/request',{'mobile':mobile,'role':role})
            self.call('/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':challenge['challengeId'],'code':challenge['testCode']})

    def call(self,path,data=None,status=200,write=True):
        headers={'Content-Type':'application/json','X-PerTime-Panel':self.role}
        if write: headers.update({'X-PerTime-Identity':'1','X-PerTime-Workspace':'1'})
        request=urllib.request.Request(base+'/api/v1'+path,headers=headers,data=None if data is None else json.dumps(data).encode())
        try: response=self.opener.open(request,timeout=30)
        except urllib.error.HTTPError as error: response=error
        with response:
            allowed=status if isinstance(status,tuple) else (status,)
            assert response.status in allowed,(path,response.status,allowed)
            payload=response.read()
            if isinstance(status,tuple):return response.status
            if payload and status==200:return json.loads(payload)

provider=Client('provider','09000002001')
other=Client('provider','09000002002')
customer=Client('customer','09000001001')
unrelated=Client('customer','09000001976')
bid=provider.call('/workspace/businesses')[0]['id']
other_id=other.call('/workspace/businesses')[0]['id']
issue=f'/workspace/customer/businesses/{bid}/check-in/issue'
redeem=f'/workspace/provider/businesses/{bid}/check-in/redeem'
other_redeem=f'/workspace/provider/businesses/{other_id}/check-in/redeem'
assert any(b['id']==bid for b in customer.call('/workspace/customer/businesses')['businesses'])
# Role/header and absent/revoked/denied relationship checks.
Client('customer').call(issue,{},401)
provider.call(issue,{},403)
customer.call(issue,{},403,write=False)
unrelated.call(issue,{},404)
customer.call('/workspace/customer/businesses/999999/check-in/issue',{},404)

def new_grant(c=customer):
    g=c.call(issue,{})
    assert re.fullmatch(r'pertime:v1:[A-Za-z0-9_-]{43}',g['code'])
    assert set(g)=={'code','expiresUtc'}
    left=(datetime.datetime.fromisoformat(g['expiresUtc'])-datetime.datetime.now(datetime.timezone.utc)).total_seconds()
    assert 115<left<=121
    return g['code']

first=new_grant()
token=new_grant()
assert first!=token
provider.call(redeem,{'code':first},404)
other.call(redeem,{'code':token},404)
other.call(other_redeem,{'code':token},404)
customer.call(redeem,{'code':token},403)
provider.call(redeem,{'code':token},403,write=False)
provider.call(redeem,{'code':'invalid'},404)
receipt=provider.call(redeem,{'code':token})
assert set(receipt)=={'id','customerRelationshipId','displayName','redeemedUtc'} and receipt['displayName']
provider.call(redeem,{'code':token},404)
# Confirm no bearer token is stored and expire a code by shifting only its
# timestamps inside this explicitly isolated acceptance fixture, not wall-clock sleep.
expired=new_grant()
digest=hashlib.sha256(expired.encode('ascii')).hexdigest().upper()
with sqlite3.connect(database,timeout=30) as c:
    row=c.execute('SELECT TokenDigest,IssuedUnixMs,ExpiresUnixMs FROM LocalCheckIns WHERE TokenDigest=?',(digest,)).fetchone()
    assert row and row[0]==digest and row[2]-row[1]==120000 and expired not in row[0]
    now=int(time.time()*1000)-1000
    assert c.execute('UPDATE LocalCheckIns SET IssuedUnixMs=?,ExpiresUnixMs=? WHERE TokenDigest=?',(now-120000,now,digest)).rowcount==1
provider.call(redeem,{'code':expired},404)
# Multiple requests from the authorized provider must consume a code exactly once.
parallel=new_grant()
with concurrent.futures.ThreadPoolExecutor(max_workers=6) as pool:
    statuses=list(pool.map(lambda _:provider.call(redeem,{'code':parallel},(200,404)),range(6)))
assert statuses.count(200)==1 and statuses.count(404)==5
# A consent revocation following issue must prevent a still unexpired code.
mobile='09000001974'
provider.call(f'/workspace/businesses/{bid}/relationships',{'mobile':mobile},204)
member=Client('customer',mobile)
pending=next(r for r in member.call('/workspace/customer/relationships') if int(r['businessId'])==bid)
member.call(issue,{},404)
decision=f"/workspace/customer/relationships/{pending['relationshipId']}/decision"
member.call(decision,{'state':'granted'},204)
before_revoke=new_grant(member)
member.call(decision,{'state':'revoked'},204)
provider.call(redeem,{'code':before_revoke},404)
member.call(issue,{},404)
print('SQLite QR API: active membership, anonymous/role/header/foreign rejection, new code invalidation, digest-only storage, expiry, concurrent single-use, replay and consent revocation passed.')
