"""Isolated local SQLite business-issued invitation, durable pending state and consent guards."""
import concurrent.futures, hashlib, http.cookiejar, json, sqlite3, ssl, sys, urllib.error, urllib.parse, urllib.request, re
base=sys.argv[1].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
database=sys.argv[2]

class Client:
    def __init__(self,role,mobile):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        issue=self.call('/identity/otp/request',{'mobile':mobile,'role':role})
        self.call('/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':issue['challengeId'],'code':issue['testCode']})
    def call(self,path,data=None,status=200,header=True):
        headers={'X-PerTime-Panel':self.role,'X-PerTime-Identity':'1','Content-Type':'application/json'}
        if header:headers['X-PerTime-Workspace']='1'
        request=urllib.request.Request(base+'/api/v1'+path,headers=headers,data=None if data is None else json.dumps(data).encode())
        try:response=self.opener.open(request,timeout=30)
        except urllib.error.HTTPError as error:response=error
        with response:
            result=response.read()
            if isinstance(status,tuple):
                assert response.status in status,(path,response.status,status)
                return response.status
            assert response.status==status,(path,response.status,status)
            return json.loads(result) if result and status==200 else None

provider=Client('provider','09000002001')
other=Client('provider','09000002002')
bid=provider.call('/workspace/businesses')[0]['id']; foreign=other.call('/workspace/businesses')[0]['id']
issue=f'/workspace/businesses/{bid}/relationships/qr/issue';redeem='/workspace/customer/relationships/qr/redeem'
prior_clients=len(provider.call(f'/workspace/businesses/{bid}/customer-records'))
customer=Client('customer','09000001951'); rival=Client('customer','09000001952')
provider.call(f'/workspace/businesses/{foreign}/relationships/qr/issue',{},404)
customer.call(issue,{},403)
provider.call(issue,{},403,header=False)
expiring=provider.call(issue,{})['code']
# Only the disposable SQLite fixture is aged; real existing data is not touched.
with sqlite3.connect(database) as db:
    db.execute('UPDATE LocalMembershipInvitations SET IssuedUnixMs=IssuedUnixMs-121000,ExpiresUnixMs=ExpiresUnixMs-121000 WHERE TokenDigest=?',(hashlib.sha256(expiring.encode('ascii')).hexdigest().upper(),))
customer.call(redeem,{'code':expiring},404)
old=provider.call(issue,{})['code']; grant=provider.call(issue,{})
code=grant['code'];assert re.fullmatch(r'pertime:invite:v1:[A-Za-z0-9_-]{43}',code)
provider.call(redeem,{'code':code},403);customer.call(redeem,{'code':old},404)
customer.call(redeem,{'code':'pertime:v1:'+'Q'*43},404)
customer.call(redeem,{'code':code},403,header=False)
# Different logged-in people compete for a single QR; only one becomes pending.
with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
    statuses=list(pool.map(lambda c:c.call(redeem,{'code':code},(200,404)),[customer,rival]))
assert sorted(statuses)==[200,404]
winner,loser=(customer,rival) if statuses[0]==200 else (rival,customer)
assert not winner.call('/workspace/customer/businesses')['businesses']
assert not loser.call('/workspace/customer/relationships')
relation=next(r for r in winner.call('/workspace/customer/relationships') if r['businessId']==str(bid))
assert relation['state']=='pending'
rid=relation['relationshipId']; assert any(r['id']==rid and r['state']=='pending' for r in provider.call(f'/workspace/businesses/{bid}/relationships'))
assert len(provider.call(f'/workspace/businesses/{bid}/customer-records'))==prior_clients
with sqlite3.connect(database) as db:
    rows=db.execute('SELECT TokenDigest,RedeemedByAccountId,RedeemedRelationshipId FROM LocalMembershipInvitations WHERE RedeemedRelationshipId=?',(int(rid),)).fetchall()
    assert len(rows)==1 and len(rows[0][0])==64 and code not in rows[0] and rows[0][1]
winner.call(redeem,{'code':code},404); loser.call(f'/workspace/customer/relationships/{rid}/decision',{'state':'granted'},404)
winner.call(f'/workspace/customer/relationships/{rid}/decision',{'state':'granted'},204)
assert any(b['id']==bid for b in winner.call('/workspace/customer/businesses')['businesses'])
winner.call(f'/workspace/customer/relationships/{rid}/decision',{'state':'revoked'},204)
assert not winner.call('/workspace/customer/businesses')['businesses']
another=provider.call(issue,{})['code'];winner.call(redeem,{'code':another},409)
other_code=provider.call(issue,{})['code'];claim=loser.call(redeem,{'code':other_code})['id']
loser.call(f'/workspace/customer/relationships/{claim}/decision',{'state':'rejected'},204)
assert not loser.call('/workspace/customer/businesses')['businesses']
print('SQLite membership invitation QR: role/header/ownership, expiry, rotation, single scan, digest, pending, explicit approval/rejection/revocation passed.')
