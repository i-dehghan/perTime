"""Run on disposable Development demo only; retains synthetic test records."""
import http.cookiejar
import json
import urllib.error
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone

BASE = 'http://127.0.0.1:5080/api/v1/workspace'

def session():
    return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))

def call(opener, path, body=None, expected=200):
    req = urllib.request.Request(BASE + path, data=None if body is None else json.dumps(body).encode(), headers={'Content-Type':'application/json','X-PerTime-Workspace':'1'})
    try:
        response = opener.open(req, timeout=10)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        assert response.code == expected, (path, response.code, expected)
        raw = response.read()
        return json.loads(raw) if raw and expected == 200 else None

admin, provider, anonymous, customer = (session() for _ in range(4))
for opener, role in [(admin,'admin'),(provider,'provider'),(customer,'customer')]:
    call(opener, '/login/'+role, {})
route = '/customer/businesses'
call(anonymous, route, expected=401)
call(provider, route, expected=403)
call(admin, route, expected=403)
suffix = uuid.uuid4().hex[:12]
category = 'Test25 category '+suffix
call(admin, '/categories', {'name':category}, 204)
cid = next(c['id'] for c in call(admin,'/categories') if c['name']==category)
call(admin,'/fields',{'categoryId':cid,'label':'Test25 field','type':'text','required':True,'options':[]},204)
fid = next(f['id'] for f in call(provider,'/fields') if f['categoryId']==cid)

def business(label):
    name = label+' '+suffix
    bid = call(provider,'/businesses/profile',{'name':name,'firstName':'Synthetic','lastName':'Provider','province':'Test','city':'Test','address':'Synthetic address'})['id']
    path = '/businesses/'+str(bid)
    call(provider,path+'/category',{'categoryId':cid},204)
    call(provider,path+'/services',{'name':'Test25 service','categoryId':cid,'intervalDays':30},204)
    sid = call(provider,path+'/services')[0]['id']
    return bid,path,sid

def visit(path,sid,mobile,value):
    client = call(provider,path+'/customer-records',{'name':'Synthetic customer','mobile':mobile})['id']
    date = datetime.now(timezone(timedelta(hours=3.5))).date().isoformat()
    call(provider,path+'/customer-visits',{'clientId':client,'serviceId':sid,'date':date,'note':'Private provider note','fields':[{'id':fid,'value':value}]},204)
    return next(v['id'] for v in call(provider,path+'/customer-visits') if v['clientId']==client)

bid,path,sid = business('Test25 related')
vid = visit(path,sid,'09120000000','Visible field')
hidden = visit(path,sid,'09120000001','Hidden field')
other,otherpath,othersid = business('Test25 unrelated')
other_visit = visit(otherpath,othersid,'09120000001','Unrelated field')
data = call(customer,route)
assert any(b['id']==bid and b['categoryName']==category and b['enabled'] for b in data['businesses'])
assert not any(b['id']==other for b in data['businesses'])
row = next(v for v in data['visits'] if v['id']==vid)
assert row['customFields'][0]['value']=='Visible field' and 'note' not in row and 'clientId' not in row
assert not any(v['id'] in (hidden,other_visit) for v in data['visits'])
setting = route+'/'+str(bid)+'/enabled'
call(customer,route+'/'+str(other)+'/enabled',{'enabled':False},404)
call(customer,setting,{},400)
call(provider,setting,{'enabled':False},403)
call(customer,setting,{'enabled':False},204)
call(customer,setting,{'enabled':False},204)
second = session()
call(second,'/login/customer',{})
data = call(second,route)
assert not next(b for b in data['businesses'] if b['id']==bid)['enabled']
assert any(v['id']==vid for v in data['visits'])
call(second,setting,{'enabled':True},204)
assert next(b for b in call(customer,route)['businesses'] if b['id']==bid)['enabled']
print('Step 25 API assertions passed; synthetic test records retained.')
