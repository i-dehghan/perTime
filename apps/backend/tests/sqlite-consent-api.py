"""Actual isolated SQLite membership regression. No external SMS or credentials."""
import datetime,http.cookiejar,json,ssl,sys,urllib.request,urllib.error,urllib.parse
base=sys.argv[1].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
verify_only='--verify-only' in sys.argv
expect_existing='--expect-existing' in sys.argv
class Client:
    def __init__(self,role,mobile):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        code=self.call('/identity/otp/request',{'mobile':mobile,'role':role})
        self.call('/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':code['challengeId'],'code':code['testCode']})
    def call(self,path,data=None,status=200):
        h={'X-PerTime-Panel':self.role,'X-PerTime-Identity':'1','X-PerTime-Workspace':'1','Content-Type':'application/json'}
        request=urllib.request.Request(base+'/api/v1'+path,headers=h,data=None if data is None else json.dumps(data).encode())
        try: response=self.opener.open(request,timeout=30)
        except urllib.error.HTTPError as error: response=error
        with response:
            assert response.status==status,(path,response.status,status)
            result=response.read()
        return json.loads(result) if result and status==200 else None
provider=Client('provider','09000002001')
bid=provider.call('/workspace/businesses')[0]['id']
path=f'/workspace/businesses/{bid}'
invite=path+'/relationships'
records=path+'/customer-records'
new='09000001977'
rejected='09000001976'
def request_rows():return provider.call(invite)
def state_for(mobile):return next(r for r in request_rows() if r['mobileHint'].endswith(mobile[-4:]))
def customer_businesses(customer):return customer.call('/workspace/customer/businesses')['businesses']
def membership_notices(actor,action):return [n for n in actor.call('/workspace/notifications') if n['action']==action]
def by_hint(actor,action,mobile):return [n for n in membership_notices(actor,action) if n['service']=='••••'+mobile[-4:]]
if verify_only:
    customer=Client('customer',new)
    assert state_for(new)['state']=='revoked' and state_for(rejected)['state']=='rejected'
    assert not customer_businesses(customer) and not any(r['mobile']==new for r in provider.call(records))
    assert len(provider.call(records))==2
    assert len(by_hint(provider,'relationship_granted',new))==1 and by_hint(provider,'relationship_granted',new)[0]['isRead']
    assert len(by_hint(provider,'relationship_revoked',new))==1
    assert len(by_hint(provider,'relationship_rejected',rejected))==1
    other_provider=Client('provider','09000002002')
    other_bid=other_provider.call('/workspace/businesses')[0]['id']
    self_customer=Client('customer','09000001974')
    profile=self_customer.call(f'/workspace/customer/explore/{other_bid}')
    assert profile['membershipState']=='revoked' and profile['direction']=='customer' and not profile['isMember']
    assert len(by_hint(other_provider,'relationship_request','09000001974'))==1
    assert len(membership_notices(self_customer,'relationship_customer_granted'))==1
    assert len(membership_notices(self_customer,'relationship_customer_revoked'))==1
    print('SQLite consent survived restart; revoked/rejected access remains blocked and role-scoped notices persist.')
    raise SystemExit(0)
assert len(provider.call(records))==2
provider.call(invite,{'mobile':'+98 9000001977'},204)
provider.call(invite,{'mobile':new},204)
row=state_for(new);rid=row['id']
assert row['state']=='pending' and new not in json.dumps(row) and 'clientId' not in row
assert not any(r['mobile']==new for r in provider.call(records))
provider.call(records,{'name':'عضو تست','mobile':new},409)
other_provider=Client('provider','09000002002')
other_provider.call(invite,status=404)
other_provider.call(invite,{'mobile':new},404)
foreign=Client('customer','09000001002')
foreign.call('/workspace/customer/relationships/'+rid+'/decision',{'state':'granted'},404)
customer=Client('customer',new)
assert not customer_businesses(customer)
explore='/workspace/customer/explore'
page=customer.call(explore+'?size=1')
assert len(page['items'])==1 and not page['items'][0]['isMember'] and not page['items'][0]['hasPhoto']
all_rows=page['items']
while page['hasMore']:
    row=page['items'][-1]
    page=customer.call(explore+f"?size=1&afterId={row['id']}&afterMember={str(row['isMember']).lower()}")
    all_rows.extend(page['items'])
assert len(all_rows)>1 and len({r['id'] for r in all_rows})==len(all_rows)
assert all(set(r)=={'id','name','city','categoryId','categoryName','mainCategoryId','mainCategoryName','isMember','isSaved','hasPhoto','isMuted','membershipState','direction'} and not r['isMember'] for r in all_rows)
provider.call(explore,status=403)
customer.call(explore+'?size=51',status=400)
customer.call(explore+'?afterId=1',status=400)
assert any(r['relationshipId']==rid and r['state']=='pending' for r in customer.call('/workspace/customer/relationships'))
assert len(membership_notices(customer,'relationship_invite'))==1
assert customer.call('/workspace/customer/relationships/request',{'businessId':bid})=={'id':rid}
assert customer.call(f'/workspace/customer/explore/{bid}')['direction']=='provider'
provider.call(f'{invite}/{rid}/decision',{'state':'granted'},409)
assert not membership_notices(other_provider,'relationship_granted')
decision='/workspace/customer/relationships/'+rid+'/decision'
customer.call(decision,{'state':'granted'},204)
assert state_for(new)['state']=='granted'
# Membership decisions must be delivered on normal notification GET, with no simulation.
accepted=by_hint(provider,'relationship_granted',new)
assert len(accepted)==1 and not accepted[0]['isRead']
assert accepted[0]['service']=='••••'+new[-4:] and new not in json.dumps(accepted)
assert len(membership_notices(customer,'relationship_customer_granted'))==1
assert not membership_notices(customer,'relationship_granted') and not by_hint(other_provider,'relationship_granted',new)
other_provider.call('/workspace/notifications/'+str(accepted[0]['id'])+'/read',{},404)
provider.call('/workspace/notifications/'+str(accepted[0]['id'])+'/read',{},204)
customer.call(decision,{'state':'granted'},204)
assert len(by_hint(provider,'relationship_granted',new))==1 and by_hint(provider,'relationship_granted',new)[0]['isRead']
assert any(b['id']==bid for b in customer_businesses(customer))
page=customer.call(explore+'?size=1')
assert page['items'][0]['isMember'] and page['items'][0]['id']==bid and page['hasMore']
member=page['items'][0]
page=customer.call(explore+f"?size=1&afterId={bid}&afterMember=true")
assert len(page['items'])==1 and not page['items'][0]['isMember'] and page['items'][0]['id']!=bid
matched=customer.call(explore+'?query='+urllib.parse.quote(member['name']))
assert matched['items'][0]['id']==bid
assert all(r['categoryId']==member['categoryId'] for r in customer.call(explore+f"?category={member['categoryId']}")['items'])
client=next(c for c in provider.call(records) if c['mobile']==new)
if expect_existing: assert client['name']=='Existing local client'
customer.call(f'/workspace/customer/businesses/{bid}/booking-options')
service=provider.call(path+'/services')[0]
visit={'clientId':client['id'],'serviceId':service['id'],'date':datetime.date.today().isoformat(),'nextDate':None,'note':'Synthetic consent history','fields':[]}
provider.call(path+'/customer-visits',visit,204)
assert any(v['clientId']==client['id'] for v in provider.call(path+'/customer-visits'))
assert len(customer.call('/workspace/customer/businesses')['visits'])==1
customer.call(decision,{'state':'revoked'},204)
assert state_for(new)['state']=='revoked'
assert len(by_hint(provider,'relationship_revoked',new))==1
assert len(membership_notices(customer,'relationship_customer_revoked'))==1
assert not customer_businesses(customer) and not any(r['mobile']==new for r in provider.call(records))
assert not any(v['clientId']==client['id'] for v in provider.call(path+'/customer-visits'))
customer.call(f'/workspace/customer/businesses/{bid}/booking-options',status=404)
public_row=next(r for r in customer.call(explore+'?size=50')['items'] if r['id']==bid)
assert not public_row['isMember'] and not public_row['hasPhoto'] and not public_row['isSaved']
customer.call(f'/workspace/customer/businesses/{bid}/photo',status=404)
customer.call(decision,{'state':'granted'},409)
provider.call(invite,{'mobile':new},409)
provider.call(path+'/customer-visits',visit,404)
provider.call(invite,{'mobile':rejected},204)
rejected_id=state_for(rejected)['id']
rejecting=Client('customer',rejected)
rejecting.call('/workspace/customer/relationships/'+rejected_id+'/decision',{'state':'rejected'},204)
assert state_for(rejected)['state']=='rejected' and not customer_businesses(rejecting)
assert len(by_hint(provider,'relationship_rejected',rejected))==1
assert len(membership_notices(rejecting,'relationship_customer_rejected'))==1
provider.call(invite,{'mobile':rejected},409)
print('SQLite consent API: pending private; cross-tenant denied; grant activates membership; revoke/reject block access; no provider bypass.')

# Customer-origin request must not activate membership before a scoped provider decision.
self_customer=Client('customer','09000001974')
other_bid=other_provider.call('/workspace/businesses')[0]['id']
self_explore=f'/workspace/customer/explore/{other_bid}'
profile=self_customer.call(self_explore)
assert not profile['isMember'] and not profile['hasPhoto'] and profile['membershipState'] is None
assert set(profile)=={'id','name','city','categoryId','categoryName','mainCategoryId','mainCategoryName','isMember','isSaved','hasPhoto','isMuted','membershipState','direction'}
other_provider.call(self_explore,status=403)
self_customer.call('/workspace/customer/explore/999999',status=404)
self_path='/workspace/customer/relationships/request'
from concurrent.futures import ThreadPoolExecutor
with ThreadPoolExecutor(max_workers=4) as pool:
    results=list(pool.map(lambda _:self_customer.call(self_path,{'businessId':other_bid}),range(4)))
first=results[0]
assert all(r==first for r in results)
rid=first['id']; assert self_customer.call(self_explore)['direction']=='customer'
assert not customer_businesses(self_customer)
assert len(by_hint(other_provider,'relationship_request','09000001974'))==1
assert not membership_notices(self_customer,'relationship_invite')
self_customer.call('/workspace/customer/relationships/'+rid+'/decision',{'state':'granted'},409)
self_customer.call(f'/workspace/customer/businesses/{other_bid}/booking-options',status=404)
decision=f'/workspace/businesses/{other_bid}/relationships/{rid}/decision'
provider.call(decision,{'state':'granted'},404)
other_provider.call(decision,{'state':'granted'},204)
other_provider.call(decision,{'state':'granted'},204)
assert self_customer.call(self_explore)['isMember']
assert len(membership_notices(self_customer,'relationship_customer_granted'))==1
assert any(b['id']==other_bid for b in customer_businesses(self_customer))
self_customer.call('/workspace/customer/relationships/'+rid+'/decision',{'state':'revoked'},204)
assert not self_customer.call(self_explore)['isMember']
self_customer.call(self_path,{'businessId':other_bid},409)
other_provider.call(decision,{'state':'granted'},409)
refused=Client('customer','09000001975')
rr=refused.call(self_path,{'businessId':other_bid})['id']
other_provider.call(f'/workspace/businesses/{other_bid}/relationships/{rr}/decision',{'state':'rejected'},204)
assert not refused.call(self_explore)['isMember']
assert len(membership_notices(refused,'relationship_customer_rejected'))==1
refused.call(self_path,{'businessId':other_bid},409)
print('SQLite customer-origin consent: private public-profile, replay, scoped provider decision, own approval denied, grant/reject/revoke and inbox verified.')
