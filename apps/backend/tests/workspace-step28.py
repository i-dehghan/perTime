"""Loopback Development demo only; tests booking lifecycle and schedule conflicts."""
from datetime import datetime,timedelta,timezone
from pathlib import Path
import runpy
fixture=runpy.run_path(str(Path(__file__).with_name('workspace-step25.py')))
call,session=fixture['call'],fixture['session']
provider,customer,admin,anonymous=(fixture[k] for k in ('provider','customer','admin','anonymous'))
bid,other,sid=(fixture[k] for k in ('bid','other','sid'))
base=f'/businesses/{bid}'
def payload(day,start='09:00',end='10:00'):
    return {'businessId':bid,'serviceId':sid,'date':day.isoformat(),'start':start,'end':end}
tomorrow=datetime.now(timezone(timedelta(hours=3.5))).date()+timedelta(days=1)
schedule=call(provider,base+'/work-schedule')
for d in schedule['days']: d.update(enabled=True,second=True,start='09:00',end='12:00',start2='14:00',end2='18:00')
holiday=tomorrow+timedelta(days=1)
schedule['holidays']=[holiday.isoformat()]
call(provider,base+'/work-schedule',schedule,204)
option=f'/customer/businesses/{bid}/booking-options'
assert call(customer,option)['services'][0]['id']==sid
call(customer,f'/customer/businesses/{other}/booking-options',expected=404)
call(provider,option,expected=403)
route='/customer/bookings'
call(anonymous,route,payload(tomorrow),401)
call(provider,route,payload(tomorrow),403)
call(customer,route,payload(holiday),409)
call(customer,route,payload(tomorrow,'11:30','14:30'),409)
call(customer,route,{**payload(tomorrow),'serviceId':2147483647},404)
one=call(customer,route,payload(tomorrow))['id']
call(customer,route,payload(tomorrow,'09:30','10:30'),409)
two=call(customer,route,payload(tomorrow,'10:00','11:00'))['id']
def row(id,actor=customer,path=route):return next(r for r in call(actor,path) if r['id']==id)
assert row(one)['status']=='pending' and row(one)['customerName']==''
status=lambda id:f'{base}/bookings/{id}/status'
call(customer,status(one),{'status':'accepted'},403)
call(provider,f'/businesses/{other}/bookings/{one}/status',{'status':'accepted'},404)
call(provider,status(one),{'status':'accepted'},204)
assert row(one)['status']=='accepted'
call(provider,status(one),{'status':'rejected'},409)
reschedule=f'{route}/{one}/reschedule'
call(customer,reschedule,{'date':tomorrow.isoformat(),'start':'10:30','end':'11:30'},409)
call(customer,reschedule,{'date':tomorrow.isoformat(),'start':'14:00','end':'15:00'},204)
assert row(one)['status']=='pending' and row(one)['start']=='14:00'
call(provider,status(one),{'status':'accepted'},204)
call(customer,f'{route}/{one}/cancel',{},204)
assert row(one)['status']=='cancelled'
call(customer,f'{route}/{one}/cancel',{},204)
call(provider,status(two),{'status':'rejected'},204)
assert row(two)['status']=='rejected'
three=call(customer,route,payload(tomorrow,'14:00','15:00'))['id']
second=session();call(second,'/login/customer',{})
assert row(three,second)['id']==three
assert row(three,provider,base+'/bookings')['customerName']=='Synthetic customer'
call(provider,status(three),{'status':'cancelled'},204)
assert row(three)['status']=='cancelled'
# Competing requests with distinct sessions must not both reserve a slot.
from concurrent.futures import ThreadPoolExecutor
import json
import urllib.request
import urllib.error
def reserve(_):
    opener=session();call(opener,'/login/customer',{})
    req=urllib.request.Request('http://127.0.0.1:5080/api/v1/workspace'+route,data=json.dumps(payload(tomorrow,'16:00','17:00')).encode(),headers={'Content-Type':'application/json','X-PerTime-Workspace':'1'})
    try:
        with opener.open(req,timeout=15) as response:return response.code
    except urllib.error.HTTPError as error:return error.code
with ThreadPoolExecutor(max_workers=2) as pool:
    assert sorted(pool.map(reserve,range(2)))==[200,409]
print('Step 28 booking, rest/holiday/conflict, lifecycle, persistence and role assertions passed.')
