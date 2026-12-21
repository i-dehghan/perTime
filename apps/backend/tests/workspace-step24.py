"""Run against a disposable, loopback-only Development demo. Creates synthetic records."""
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
call(admin, '/login/admin', {})
call(provider, '/login/provider', {})
call(customer, '/login/customer', {})
call(anonymous, '/fields', expected=401)
call(customer, '/fields', expected=403)
suffix = uuid.uuid4().hex[:12]
category = 'Test24 category ' + suffix
business = 'Test24 business ' + suffix
call(admin, '/categories', {'name':category}, 204)
cid = next(c['id'] for c in call(admin, '/categories') if c['name']==category)
field = {'categoryId':cid,'label':'Test24 mileage','type':'number','required':True,'options':[]}
call(provider, '/fields', field, 403)
call(admin, '/fields', field, 204)
call(admin, '/fields', field, 409)
call(admin, '/fields', {**field,'label':'Test24 invalid','type':'select','options':['a']}, 400)
fid = next(f['id'] for f in call(provider, '/fields') if f['categoryId']==cid)
call(provider, '/businesses', {'name':business}, 204)
bid = next(b['id'] for b in call(provider, '/businesses') if b['name']==business)
path = '/businesses/' + str(bid)
call(provider, path+'/services', {'name':'Test24 service','categoryId':cid,'intervalDays':30}, 204)
sid = call(provider, path+'/services')[0]['id']
client = call(provider, path+'/customer-records', {'name':'Synthetic Test24','mobile':'09120000000'})['id']
date = datetime.now(timezone(timedelta(hours=3.5))).date().isoformat()
visit = {'clientId':client,'serviceId':sid,'date':date,'nextDate':None,'note':'Synthetic test'}
call(provider, path+'/customer-visits', visit, 400)
call(provider, path+'/customer-visits', {**visit,'fields':[{'id':fid,'value':'invalid'}]}, 400)
call(provider, path+'/customer-visits', {**visit,'fields':[{'id':fid+1000000,'value':'1'}]}, 400)
call(provider, path+'/customer-visits', {**visit,'fields':[{'id':fid,'value':'123.5'}]}, 204)
rows = call(provider, path+'/customer-visits')
assert len(rows)==1 and rows[0]['customFields'][0]['value']=='123.5'
vid = rows[0]['id']
call(admin, '/fields', {**field,'label':'New required field'}, 204)
call(provider, path+'/customer-visits', {**visit,'id':vid,'fields':[{'id':fid,'value':'124'}]}, 204)
call(provider, path+'/customer-visits', {**visit,'id':vid}, 204)
rows = call(provider, path+'/customer-visits')
assert len(rows)==1 and len(rows[0]['customFields'])==1 and rows[0]['customFields'][0]['value']=='124'
call(customer, path+'/customer-visits', expected=403)
call(admin, path+'/customer-visits', expected=403)
call(provider, '/businesses/2147483647/customer-visits', expected=404)
print('Step 24 demo API assertions passed; synthetic test records retained.')
