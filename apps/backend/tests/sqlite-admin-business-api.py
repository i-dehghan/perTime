"""Actual SQLite catalog admin/owner restrictions, service deactivation without deletion."""
import datetime,http.cookiejar,json,os,ssl,sys,urllib.request,urllib.error,urllib.parse,uuid
base=sys.argv[1].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
class Client:
    def __init__(self,role,mobile=None):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if mobile:
            challenge=self.call('/identity/otp/request',{'mobile':mobile,'role':role})
            self.call('/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':challenge['challengeId'],'code':challenge['testCode']})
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
customer=Client('customer','09000001001')
foreign=Client('provider','09000002002')
bid=provider.call('/workspace/businesses')[0]['id'];prefix=f'/workspace/businesses/{bid}'
service=provider.call(prefix+'/services')[0]
name='Synthetic service '+uuid.uuid4().hex[:8]
payload={'name':name,'categoryId':service['categoryId'],'intervalDays':1}
provider.call(prefix+'/services',payload,204)
provider.call(prefix+'/services',payload,409)
created=next(r for r in provider.call(prefix+'/service-catalog') if r['name']==name)
sid=created['id'];assert created['isActive']
path=f'{prefix}/services/{sid}/active'
foreign.call(path,{'isActive':False},404)
customer.call(path,{'isActive':False},403)
provider.call('/workspace/admin/businesses',status=403)
customer.call('/workspace/admin/businesses',status=403)
customer.call('/workspace/admin/businesses',{'name':'Forbidden'},403)
options=f'/workspace/customer/businesses/{bid}/booking-options'
assert any(r['id']==sid for r in customer.call(options)['services'])
client=next(r for r in provider.call(prefix+'/customer-records') if r['mobile']=='09000001001')
today=datetime.date.today().isoformat()
visit={'serviceId':sid,'clientId':client['id'],'date':today,'nextDate':None,'note':'Synthetic deactivation history','fields':[]}
provider.call(prefix+'/customer-visits',visit,204)
saved=next(r for r in provider.call(prefix+'/customer-visits') if r['serviceId']==sid)
# Existing customer bookings survive deactivation. Find future workday from actual schedule.
schedule_info=customer.call(options)['schedule']
schedule=schedule_info['days']
day=datetime.date.today()+datetime.timedelta(days=21)
for offset in range(7):
    candidate=day+datetime.timedelta(days=offset)
    work=schedule[(candidate.weekday()+2)%7]
    if work['enabled'] and work['start']<work['end']:
        start=work['start'];parts=start.split(':');end=(datetime.datetime.combine(candidate,datetime.time(int(parts[0]),int(parts[1])))+datetime.timedelta(minutes=schedule_info["slotMinutes"])).strftime('%H:%M')
        if end<=work['end']:break
else:raise AssertionError('No valid workday')
reservation={'businessId':bid,'serviceId':sid,'date':candidate.isoformat(),'start':start,'end':end}
booking=customer.call('/workspace/customer/bookings',reservation)
provider.call(path,{'isActive':False},204)
provider.call(path,{'isActive':False},204)
assert not next(r for r in provider.call(prefix+'/service-catalog') if r['id']==sid)['isActive']
assert not any(r['id']==sid for r in provider.call(prefix+'/services'))
assert not any(r['id']==sid for r in customer.call(options)['services'])
customer.call('/workspace/notifications/simulate',{},204)
assert not any(r['kind']=='reminder' and r['service']==name for r in customer.call('/workspace/notifications'))
customer.call('/workspace/customer/bookings',reservation,404)
provider.call(prefix+'/customer-visits',visit,404)
assert any(r['id']==saved['id'] for r in provider.call(prefix+'/customer-visits'))
assert any(r['id']==booking['id'] for r in customer.call('/workspace/customer/bookings'))
customer.call('/workspace/customer/bookings/'+str(booking['id'])+'/reschedule',{'date':candidate.isoformat(),'start':start,'end':end},409)
provider.call(prefix+'/bookings/'+str(booking['id'])+'/status',{'status':'accepted'},204)
provider.call(prefix+'/customer-visits',{**visit,'id':saved['id']},204)
provider.call(path,{'isActive':True},204)
assert any(r['id']==sid for r in customer.call(options)['services'])
provider.call(path,{'isActive':False},204)
print('SQLite service lifecycle: provider ownership, inactive availability and writes blocked, historic visit editable and booking retained, reactivation passed.')

username=os.environ.get('PERTIME_TEST_ADMIN_USERNAME')
password=os.environ.get('PERTIME_TEST_ADMIN_PASSWORD')
if not username or not password:
    print('SQLite admin create/edit test skipped: optional private local administrator credentials absent.')
    raise SystemExit(0)
admin=Client('admin')
admin.call('/identity/admin/login',{'username':username,'password':password})
category='سوپرمارکت '+uuid.uuid4().hex[:8]
admin.call('/workspace/categories',{'name':category},204)
cat=next(r for r in admin.call('/workspace/categories') if r['name']==category)
admin.call('/workspace/fields',{'categoryId':cat['id'],'label':'نوع خرید','type':'text','required':True,'options':[]},204)
assert any(r['categoryId']==cat['id'] and r['label']=='نوع خرید' for r in admin.call('/workspace/fields'))
biz={'name':'فروشگاه آزمایشی '+uuid.uuid4().hex[:8],'categoryId':cat['id'],'ownerMobile':'09000001001','province':'تهران','city':'تهران','address':'نشانی آزمایشی'}
# An existing customer who has not verified as provider cannot be assigned a business.
admin.call('/workspace/admin/businesses',biz,404)
fresh=Client('provider','09000001945')
assert not fresh.call('/workspace/businesses')
biz['ownerMobile']='09000001945'
created=admin.call('/workspace/admin/businesses',biz)
newid=created['id']
admin.call('/workspace/admin/businesses',biz,409)
row=next(r for r in admin.call('/workspace/admin/businesses') if r['id']==newid)
assert row['categoryName']==category and row['status']=='registered' and row['ownerHint']=='••••1945' and row['activeServices']==0
assert not any('09000001945' in str(r) for r in admin.call('/workspace/admin/businesses'))
assert fresh.call('/workspace/businesses')==[{'id':newid,'name':biz['name']}]
foreign.call(f'/workspace/businesses/{newid}/profile',status=404)
admin.call(f'/workspace/admin/businesses/{newid}',{**biz,'name':'مالک تغییر کند','ownerMobile':'09000002001'},400)
edited={**biz,'name':biz['name']+' ویرایش','ownerMobile':None}
admin.call(f'/workspace/admin/businesses/{newid}',edited)
assert fresh.call('/workspace/businesses')==[{'id':newid,'name':edited['name']}]
fresh.call(f'/workspace/businesses/{newid}/services',{'name':'خرید هفتگی','categoryId':cat['id'],'intervalDays':7},204)
assert next(r for r in admin.call('/workspace/admin/businesses') if r['id']==newid)['activeServices']==1
admin.call(f'/workspace/admin/businesses/{newid}',{**edited,'categoryId':service['categoryId']},409)
assert next(r for r in admin.call('/workspace/admin/records/businesses') if r['id']==newid)['status']=='registered'
print('SQLite admin business: category and field persisted, verified provider ownership, duplicate and transfer denial, edit and service count passed.')
