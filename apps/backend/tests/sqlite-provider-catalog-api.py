"""Provider-specific service fields, category transitions and history preservation, isolated SQLite only."""
import datetime,http.cookiejar,json,ssl,sys,urllib.request,urllib.error,urllib.parse,uuid
base=sys.argv[1].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
class Client:
    def __init__(self,role,mobile):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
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
        return json.loads(result) if result and status in (200,409) else None
provider=Client('provider','09000001947')
customer=Client('customer','09000001948')
foreign=Client('provider','09000002001')
suffix=uuid.uuid4().hex[:6]
categories=provider.call('/workspace/categories')
barber=next(r for r in categories if r['name']=='آرایشگاه')['id']
other=next(r for r in categories if r['name']=='دندانپزشکی')['id']
bid=provider.call('/workspace/businesses/profile',{'name':'Synthetic catalog '+suffix,'firstName':'آرش','lastName':'آزمایشی','province':'تهران','city':'تهران','address':'نشانی آزمایشی'})['id']
path=f'/workspace/businesses/{bid}'
foreign.call(path+'/category',{'categoryId':barber},404)
provider.call(path+'/category',{'categoryId':barber},204)
assert provider.call(path+'/profile')['categoryId']==barber
name='پیرایش داماد '+suffix
other_name='اصلاح مو '+suffix
for service_name in (name,other_name):provider.call(path+'/services',{'name':service_name,'categoryId':barber,'intervalDays':30},204)
services=provider.call(path+'/services')
sid=next(s['id'] for s in services if s['name']==name)
sid2=next(s['id'] for s in services if s['name']==other_name)
sp=path+'/services/'+str(sid)
sp2=path+'/services/'+str(sid2)
assert provider.call(path+'/category',{'categoryId':other},409)['reason']=='active_services'
provider.call(path+'/category',{'categoryId':barber},204)
field={'label':'مدل کوتاهی '+suffix,'type':'select','options':['کلاسیک','مدرن']}
foreign.call(sp+'/fields',status=404)
foreign.call(sp+'/fields',field,404)
customer.call(sp+'/fields',status=403)
provider.call(sp+'/fields',{'label':'Malformed','type':'select','options':['تنها']},400)
provider.call(sp+'/fields',field,204)
provider.call(sp+'/fields',field,409)
provider.call(sp2+'/fields',{'label':'توضیح مو '+suffix,'type':'text','options':[]},204)
provider.call(sp+'/fields',{'label':'مدت دقیقه '+suffix,'type':'number','options':[]},204)
own=provider.call(sp+'/fields')
assert len(own)==2 and all(r['required'] is False for r in own)
visit_fields=provider.call(path+'/service-visit-fields')
assert len(visit_fields)==3 and all(r['id']<0 for r in visit_fields)
select_field=next(r for r in visit_fields if r['serviceId']==sid and r['type']=='select')
num_field=next(r for r in visit_fields if r['serviceId']==sid and r['type']=='number')
foreign_field=next(r for r in visit_fields if r['serviceId']==sid2)
foreign.call(path+'/service-visit-fields',status=404)
select_management=next(f for f in own if f['label']==select_field['label'])
foreign.call(sp+'/fields/'+str(select_management['id'])+'/active',{'isActive':False},404)
provider.call(sp2+'/fields/'+str(select_management['id'])+'/active',{'isActive':False},404)
# Actual consent is required before visits and bookings are written.
provider.call(path+'/relationships',{'mobile':'09000001948'},204)
relationship=next(r for r in customer.call('/workspace/customer/relationships') if r['businessId']==str(bid))
customer.call('/workspace/customer/relationships/'+relationship['relationshipId']+'/decision',{'state':'granted'},204)
client=provider.call(path+'/customer-records')[0]['id']
today=datetime.date.today().isoformat()
visit={'clientId':client,'serviceId':sid,'date':today,'nextDate':None,'note':'Synthetic optional service fields','fields':[{'id':select_field['id'],'value':'کلاسیک'},{'id':num_field['id'],'value':'45'}]}
provider.call(path+'/customer-visits',{**visit,'fields':[{'id':select_field['id'],'value':'نامعتبر'}]},400)
provider.call(path+'/customer-visits',{**visit,'fields':[{'id':num_field['id'],'value':'not a number'}]},400)
provider.call(path+'/customer-visits',{**visit,'fields':[{'id':foreign_field['id'],'value':'foreign service'}]},400)
provider.call(path+'/customer-visits',visit,204)
history=provider.call(path+'/customer-visits')
historical=next(v for v in history if v['note']==visit['note'])
assert any(f['id']==select_field['id'] and f['value']=='کلاسیک' for f in historical['customFields'])
assert any(v['id']==historical['id'] and any(f['id']==num_field['id'] and f['value']=='45' for f in v['customFields']) for v in customer.call('/workspace/customer/businesses')['visits'])
# Rename before a booking is safe; snapshots and interval on past visits don't change.
renamed=name+' ویرایش'
foreign.call(sp,{'name':renamed,'intervalDays':60},404)
provider.call(sp,{'name':renamed,'intervalDays':60},204)
provider.call(sp+'/fields/'+str(select_management['id'])+'/active',{'isActive':False},204)
assert select_field['id'] not in {f['id'] for f in provider.call(path+'/service-visit-fields')}
provider.call(path+'/customer-visits',{**visit,'id':historical['id'],'note':'Synthetic preserved visit'},204)
historical_after=next(v for v in provider.call(path+'/customer-visits') if v['id']==historical['id'])
assert historical_after['service']==name and historical_after['nextDate']==historical['nextDate'] and historical_after['baseDue']==historical['baseDue']
assert historical_after['customFields']==historical['customFields']
provider.call(path+'/customer-visits',{**visit,'note':'Synthetic new interval','fields':[{'id':select_field['id'],'value':'کلاسیک'}]},400)
provider.call(path+'/customer-visits',{**visit,'note':'Synthetic new interval','fields':[]},204)
new_visit=next(v for v in provider.call(path+'/customer-visits') if v['note']=='Synthetic new interval')
assert new_visit['service']==renamed and new_visit['baseDue']==(datetime.date.fromisoformat(today)+datetime.timedelta(days=60)).isoformat()
assert select_field['id'] not in {f['id'] for f in new_visit['customFields']}
provider.call(sp+'/fields/'+str(select_management['id'])+'/active',{'isActive':True},204)
assert select_field['id'] in {f['id'] for f in provider.call(path+'/service-visit-fields')}
# A booked label must not change; pending old booking remains approvable after explicit category change.
work={'enabled':True,'start':'10:00','end':'19:00','second':False,'start2':'15:00','end2':'18:00'}
provider.call(path+'/work-schedule',{'days':[work]*7,'holidays':[],'slotMinutes':30},204)
book={'businessId':bid,'serviceId':sid,'date':(datetime.date.today()+datetime.timedelta(days=2)).isoformat(),'start':'12:00','end':'12:30'}
booking=customer.call('/workspace/customer/bookings',book)
assert provider.call(sp,{'name':name+' ممنوع','intervalDays':60},409)['reason']=='booking_history'
provider.call(sp,{'name':renamed,'intervalDays':90},204)
for service_id in (sid,sid2): provider.call(path+'/services/'+str(service_id)+'/active',{'isActive':False},204)
provider.call(path+'/category',{'categoryId':other},204)
assert provider.call(path+'/profile')['categoryId']==other
provider.call(sp+'/active',{'isActive':True},409)
assert not provider.call(path+'/services') and not provider.call(path+'/service-visit-fields')
assert len(provider.call(sp+'/fields'))==2
provider.call(path+'/bookings/'+str(booking['id'])+'/status',{'status':'accepted'},204)
assert any(b['id']==booking['id'] and b['service']==renamed and b['status']=='accepted' for b in customer.call('/workspace/customer/bookings'))
assert any(v['id']==historical['id'] and v['service']==name for v in provider.call(path+'/customer-visits'))
provider.call(path+'/services',{'name':name,'categoryId':other,'intervalDays':12},204)
options=customer.call(f'/workspace/customer/businesses/{bid}/booking-options')['services']
assert len(options)==1 and options[0]['categoryId']==other and options[0]['id'] not in (sid,sid2)
print('SQLite provider catalog: explicit category switching, scoped optional service fields, valid snapshots, history-safe rename/interval, inactive previous category and bookings preserved.')
