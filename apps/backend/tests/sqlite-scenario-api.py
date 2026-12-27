"""Private scenario import regression using synthetic, non-real account numbers."""
import datetime,http.cookiejar,json,ssl,sys,urllib.request,urllib.error,urllib.parse
base=sys.argv[1].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
class Client:
    def __init__(self,role,mobile):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        challenge=self.call('/identity/otp/request',{'mobile':mobile,'role':role})
        self.call('/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':challenge['challengeId'],'code':challenge['testCode']})
    def call(self,path,data=None,status=200,raw=False):
        headers={'X-PerTime-Panel':self.role,'X-PerTime-Identity':'1','X-PerTime-Workspace':'1','Content-Type':'application/json'}
        request=urllib.request.Request(base+'/api/v1'+path,headers=headers,data=None if data is None else json.dumps(data).encode())
        try: response=self.opener.open(request,timeout=30)
        except urllib.error.HTTPError as error: response=error
        with response:
            assert response.status==status,(path,response.status,status)
            result=response.read()
        return result if raw else json.loads(result) if result and status==200 else None
customer=Client('customer','09000003990')
barber=Client('provider','09000003991')
auto=Client('provider','09000003992')
assert customer.call('/identity/me')['displayName']=='ایمان آزمایشی'
providers=[barber,auto]
businesses=[p.call('/workspace/businesses') for p in providers]
assert all(len(b)==1 for b in businesses)
ids=[b[0]['id'] for b in businesses]
if '--verify-only' in sys.argv:
    assert len(customer.call('/workspace/customer/businesses')['businesses'])==2
    assert len(customer.call('/workspace/customer/bookings'))==2
    assert all(len(p.call(f'/workspace/businesses/{bid}/services'))==n for p,bid,n in zip(providers,ids,[5,7]))
    print('Local scenario restart: services, granted invitations and appointments retained.')
    raise SystemExit(0)
assert not customer.call('/workspace/customer/businesses')['businesses']
requests=customer.call('/workspace/customer/relationships')
assert len(requests)==2 and all(r['state']=='pending' for r in requests)
for req in requests:
    customer.call('/workspace/customer/businesses/'+req['businessId']+'/booking-options',status=404)
    customer.call('/workspace/customer/businesses/'+req['businessId']+'/booking-availability?date='+datetime.date.today().isoformat(),status=404)
    customer.call('/workspace/customer/businesses/'+req['businessId']+'/photo',status=404)
    customer.call('/workspace/customer/relationships/'+req['relationshipId']+'/decision',{'state':'granted'},204)
assert len(customer.call('/workspace/customer/businesses')['businesses'])==2
assert all(b['hasPhoto'] for b in customer.call('/workspace/customer/businesses')['businesses'])
for i,(provider,bid,end,service_name) in enumerate(zip(providers,ids,['19:00','20:00'],['پیرایش داماد','تعویض شمع'])):
    path=f'/workspace/businesses/{bid}'
    assert provider.call(path+'/profile')['hasPhoto']
    photo=provider.call(f'/workspace/provider/businesses/{bid}/photo',raw=True)
    assert photo.startswith(b'\xff\xd8\xff') and customer.call(f'/workspace/customer/businesses/{bid}/photo',raw=True)==photo
    schedule=provider.call(path+'/work-schedule')
    provider.call(path+'/work-schedule',{**schedule,'slotMinutes':4},400)
    provider.call(path+'/work-schedule',{**schedule,'slotMinutes':30},204)
    options=customer.call(f'/workspace/customer/businesses/{bid}/booking-options')
    assert options['schedule']['slotMinutes']==30
    assert all(d['enabled'] and d['start']=='10:00' and d['end']==end and not d['second'] for d in options['schedule']['days'])
    assert len(options['services'])==[5,7][i]
    service=next(s for s in options['services'] if s['name']==service_name)
    date=datetime.date.today()+datetime.timedelta(days=1)
    while date.weekday()!=4: date+=datetime.timedelta(days=1)
    booking={'businessId':bid,'serviceId':service['id'],'date':date.isoformat(),'start':f'{11+i}:00','end':f'{11+i}:30'}
    availability=f'/workspace/customer/businesses/{bid}/booking-availability?date={date.isoformat()}'
    expected=[{'start':'10:00','end':end}] if i==0 else [{'start':'10:00','end':'11:00'},{'start':'11:30','end':end}]
    assert customer.call(availability)==expected
    slots=customer.call(availability+'&slots=true')
    assert {'start':'10:00','end':'10:30'} in slots
    assert all((datetime.datetime.strptime(r['end'],'%H:%M')-datetime.datetime.strptime(r['start'],'%H:%M')).seconds==1800 for r in slots)
    customer.call('/workspace/customer/bookings',{**booking,'start':'10:10','end':'10:40'},409)
    customer.call('/workspace/customer/bookings',{**booking,'start':'10:00','end':'11:00'},409)
    provider.call(availability,status=403)
    if i==1:
        customer.call(availability+'&exclude='+str(barber_booking_id),status=404)
        customer.call('/workspace/customer/bookings',{**booking,'start':'11:00','end':'11:30'},409)

    customer.call('/workspace/customer/bookings',{**booking,'start':'09:00','end':'09:30'},409)
    customer.call('/workspace/customer/bookings',{**booking,'start':end,'end':'21:00'},409)
    created=customer.call('/workspace/customer/bookings',booking)
    if i==0:
        barber_booking_id=created['id']
        reminder_path=f'/workspace/customer/bookings/{barber_booking_id}/reminder'
        assert customer.call(reminder_path)['enabled'] is False
        provider.call(reminder_path,status=403)
        preference={'enabled':True,'amount':30,'unit':'days','smsEnabled':True,'pushEnabled':True}
        customer.call(reminder_path,{**preference,'amount':31},400)
        customer.call(reminder_path,preference,204)
        assert all(customer.call(reminder_path)[k]==v for k,v in preference.items())
        assert not any(n['kind']=='appointment_reminder' for n in customer.call('/workspace/notifications'))
    # The newly reserved range is removed; an owned reschedule can exclude only itself.
    remaining=customer.call(availability)
    assert remaining!=expected and all(set(r)=={'start','end'} for r in remaining)
    assert not any(r['start']<=booking['start'] and r['end']>=booking['end'] for r in remaining)
    assert customer.call(availability+'&exclude='+str(created['id']))==expected

    provider.call(path+'/work-schedule',{**schedule,'slotMinutes':45},204)
    provider.call(path+'/bookings/'+str(created['id'])+'/status',{'status':'accepted'},204)
    if i==0:
        notice=lambda: [n for n in customer.call('/workspace/notifications') if n['kind']=='appointment_reminder']
        assert len(notice())==1 and notice()[0]['date']==booking['date']
        assert len(notice())==1  # repeat read is idempotent
        assert not any(n['kind']=='appointment_reminder' for n in provider.call('/workspace/notifications'))
    provider.call(path+'/work-schedule',{**schedule,'slotMinutes':30},204)
    providers[1-i].call(path+'/bookings',status=404)
    if i==1:
        fields=[f for f in provider.call('/workspace/fields') if f['categoryId']==service['categoryId']]
        assert {'مدل خودرو','کارکرد خودرو'} <= {f['label'] for f in fields if f['required']}
        client=provider.call(path+'/customer-records')[0]
        visit={'clientId':client['id'],'serviceId':service['id'],'date':datetime.date.today().isoformat(),'nextDate':None,'note':'Synthetic scenario visit','fields':[]}
        provider.call(path+'/customer-visits',visit,400)
        values=[{'id':f['id'],'value':'سمند' if f['type']=='text' else '45000'} for f in fields if f['required']]
        provider.call(path+'/customer-visits',{**visit,'fields':values},204)
assert len(customer.call('/workspace/customer/bookings'))==2
print('Local scenario: real OTP, consent, two service bookings on Friday, schedule boundaries, cross-tenant denial and required vehicle data passed.')
