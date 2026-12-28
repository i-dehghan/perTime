"""Verify default additive local fixtures across an upgrade and restart. Synthetic data only."""
import datetime,http.cookiejar,json,sqlite3,ssl,sys,tempfile,urllib.error,urllib.parse,urllib.request
from pathlib import Path

mode=sys.argv[1]
database=Path(sys.argv[2]).resolve()
assert database.is_file() and database.name=='pertime.db' and database.parent.name=='sqlite'
assert database.is_relative_to(Path(tempfile.gettempdir()).resolve()) and database.parent.parent.name.startswith('tmp.')
snapshot=Path(sys.argv[3])
tables=['LocalAcceptanceAccounts','DemoBusinesses','DemoBusinessProfiles','DemoServices','DemoClients','DemoClientMobiles','DemoClientVisits','DemoVisitFields','DemoBookings','DemoWorkSchedules','LocalGrantedClients','LocalBusinessRelationships','LocalMembershipEvents','DemoCustomerDueOverrides','DemoCustomerBusinessSettings','DemoCustomerWeekdays','DemoNotifications','LocalScenarioImports']
db=sqlite3.connect(database)
def rows(table):
    # Test data is synthetic, but values are never printed; only compare rows.
    return db.execute('SELECT * FROM '+table).fetchall()
def scalar(query,args=()):
    return db.execute(query,args).fetchone()[0]
def capture(path):
    path.write_text(json.dumps({table:rows(table) for table in tables}))
def preserved(path):
    for table,old in json.loads(path.read_text()).items():
        assert set(map(tuple,old)) <= set(rows(table)),table

if mode=='before':
    capture(snapshot)
    # Reserve one number with an existing user-created account to exercise the
    # non-destructive collision policy. It must not be assigned any fixture access.
    db.execute("INSERT INTO LocalAcceptanceAccounts VALUES(?,?,?)",
               ("retained-fixture-collision-account","+989000004012","کاربر ثبت‌شده قبلی"))
    db.commit()
    capture(snapshot)
    raise SystemExit(0)

assert scalar("SELECT COUNT(*) FROM LocalExpandedFixtureImports")==1
assert scalar("SELECT COUNT(*) FROM LocalAcceptanceAccounts WHERE Mobile BETWEEN ? AND ?",("+989000004001","+989000004012"))==12
assert scalar("SELECT COUNT(*) FROM LocalAcceptanceAccounts WHERE Mobile BETWEEN ? AND ?",("+989000005001","+989000005014"))==14
assert scalar("SELECT DisplayName FROM LocalAcceptanceAccounts WHERE Mobile=?",("+989000004012",))=="کاربر ثبت‌شده قبلی"
assert scalar("SELECT COUNT(*) FROM LocalBusinessRelationships WHERE Mobile=?",("09000004012",))==0
shop_filter="SELECT b.Id FROM DemoBusinesses b JOIN LocalAcceptanceAccounts a ON a.Id=b.Owner WHERE a.Mobile BETWEEN '+989000005001' AND '+989000005014'"
assert scalar("SELECT count(*) FROM ("+shop_filter+")")==14
assert scalar("SELECT count(*) FROM DemoServices WHERE BusinessId IN ("+shop_filter+")")==28
assert scalar("SELECT count(*) FROM DemoWorkSchedules WHERE BusinessId IN ("+shop_filter+")")==14
assert scalar("SELECT count(*) FROM DemoBusinesses WHERE Id IN ("+shop_filter+") AND Id NOT IN (SELECT BusinessId FROM DemoBusinessProfiles WHERE CategoryId IS NOT NULL AND Province<>'' AND City<>'' AND Address<>'')")==0
# No private details for pending rows; grants always agree with clients and active access.
assert scalar("SELECT count(*) FROM LocalBusinessRelationships r WHERE r.BusinessId IN ("+shop_filter+") AND r.State='pending' AND (r.ClientId IS NOT NULL OR r.DecidedUtc IS NOT NULL)")==0
assert scalar("SELECT count(*) FROM LocalBusinessRelationships r WHERE r.BusinessId IN ("+shop_filter+") AND r.State='granted' AND NOT EXISTS(SELECT 1 FROM DemoClientMobiles m JOIN LocalGrantedClients g ON g.ClientId=m.ClientId WHERE m.ClientId=r.ClientId AND m.BusinessId=r.BusinessId AND m.Mobile=r.Mobile)")==0
if mode=='after':
    preserved(snapshot)
    # One intentionally occupied number is skipped; every other generated fixture is installed.
    assert scalar("SELECT count(*) FROM LocalBusinessRelationships WHERE BusinessId IN ("+shop_filter+") AND State='granted'")==38
    assert scalar("SELECT count(*) FROM LocalBusinessRelationships WHERE BusinessId IN ("+shop_filter+") AND State='pending'")==14
    assert scalar("SELECT count(*) FROM DemoClientVisits WHERE BusinessId IN ("+shop_filter+")")==76
    assert scalar("SELECT count(*) FROM DemoBookings WHERE BusinessId IN ("+shop_filter+")")==38
    assert scalar("SELECT count(*) FROM DemoVisitFields f JOIN DemoClientVisits v ON f.VisitId=v.Id WHERE v.BusinessId IN ("+shop_filter+")")==76
    # Every appointment and visit belongs to its business/service/client; no overlapping
    # active appointments across businesses for a customer or within one business.
    assert scalar("SELECT count(*) FROM DemoBookings q JOIN DemoBookings r ON q.Id<r.Id AND q.Date=r.Date AND q.Start<r.End AND q.End>r.Start AND (q.BusinessId=r.BusinessId OR q.CustomerId=r.CustomerId) AND q.Status IN ('pending','accepted') AND r.Status IN ('pending','accepted') WHERE q.BusinessId IN ("+shop_filter+") OR r.BusinessId IN ("+shop_filter+")")==0
    assert scalar("SELECT count(*) FROM DemoClientVisits v JOIN DemoServices s ON s.Id=v.ServiceId JOIN DemoClients c ON c.Id=v.ClientId WHERE v.BusinessId IN ("+shop_filter+") AND (s.BusinessId<>v.BusinessId OR c.BusinessId<>v.BusinessId OR s.CategoryId<>v.CategoryId OR julianday(v.BaseDue)-julianday(v.Date)<>s.IntervalDays)")==0
    for date,start,end,schedule in db.execute("SELECT q.Date,q.Start,q.End,w.ScheduleJson FROM DemoBookings q JOIN DemoWorkSchedules w ON w.BusinessId=q.BusinessId WHERE q.BusinessId IN ("+shop_filter+")"):
        sch=json.loads(schedule)
        day=sch['Days'][(datetime.date.fromisoformat(date).weekday()+2)%7]
        minutes=lambda t:int(t[:2])*60+int(t[3:])
        assert day['Enabled'] and day['Start']<=start<end<=day['End']
        assert minutes(end)-minutes(start)==sch['SlotMinutes'] and (minutes(start)-minutes(day['Start']))%sch['SlotMinutes']==0
    for (raw,) in db.execute("SELECT f.SnapshotJson FROM DemoVisitFields f JOIN DemoClientVisits v ON v.Id=f.VisitId WHERE v.BusinessId IN ("+shop_filter+")"):
        assert all(not field['Required'] or field['Value'] for field in json.loads(raw))
elif mode=='restart':
    preserved(snapshot)
    assert scalar("SELECT DisplayName FROM LocalAcceptanceAccounts WHERE Mobile=?",("+989000004001",))=="آرمان نوری ویرایش‌شده"
    assert scalar("SELECT count(*) FROM LocalBusinessRelationships WHERE BusinessId IN ("+shop_filter+") AND State='revoked'")==1
    assert scalar("SELECT count(*) FROM DemoClientVisits WHERE BusinessId IN ("+shop_filter+")")==76
    # All rows after editing and revocation survived. A second import may not append duplicates.
    for table,old in json.loads(snapshot.read_text()).items():
        assert set(map(tuple,old))==set(rows(table)),table
    print('Expanded SQLite fixtures persisted after restart without duplicate rows, reverted names or regranted consent.')
    raise SystemExit(0)
else:
    raise SystemExit('Unknown fixture verification mode')
db.close()

base=sys.argv[4].rstrip('/')
address=urllib.parse.urlsplit(base)
assert address.scheme=='https' and address.hostname in ('localhost','127.0.0.1')
class Client:
    def __init__(self,role,mobile=None):
        self.role=role
        self.opener=urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if mobile:
            ch=self.call('/identity/otp/request',{'mobile':mobile,'role':role})
            self.call('/identity/otp/verify',{'mobile':mobile,'role':role,'challengeId':ch['challengeId'],'code':ch['testCode']})
    def call(self,path,data=None,status=200):
        h={'X-PerTime-Panel':self.role,'X-PerTime-Identity':'1','X-PerTime-Workspace':'1','Content-Type':'application/json'}
        request=urllib.request.Request(base+'/api/v1'+path,headers=h,data=None if data is None else json.dumps(data).encode())
        try: response=self.opener.open(request,timeout=30)
        except urllib.error.HTTPError as error: response=error
        with response:
            assert response.status==status,(path,response.status,status)
            result=response.read()
        return json.loads(result) if result and status==200 else None

Client('customer').call('/identity/otp/request',{'mobile':'02112345678','role':'customer'},400)
customer=Client('customer','۰۹۰۰۰۰۰۴۰۰۱')
provider=Client('provider','09000005001')
# First business has a synthetic pending request from number 4009.
pending=Client('customer','09000004009')
foreign=Client('provider','09000005002')
assert customer.call('/identity/me')['displayName']=='آرمان نوری'
assert provider.call('/identity/me')['displayName']=='فرهاد باقری'
bid=provider.call('/workspace/businesses')[0]['id']
path=f'/workspace/businesses/{bid}'
assert len(provider.call(path+'/customer-records'))==3
foreign.call(path+'/customer-records',status=404)
assert pending.call('/workspace/customer/businesses/'+str(bid)+'/booking-options',status=404) is None
relationship=next(r for r in pending.call('/workspace/customer/relationships') if r['businessId']==str(bid))
assert relationship['state']=='pending'
member_businesses=customer.call('/workspace/customer/businesses')
assert len(member_businesses['businesses'])>=2 and len(member_businesses['visits'])>=4
all_items=[]
cursor=''
while True:
    page=customer.call('/workspace/customer/explore'+cursor)
    items=page['items']
    if not all_items: assert len(items)==12 and page['hasMore']
    all_items.extend(items)
    if not page['hasMore']:break
    last=items[-1]
    cursor='?afterId='+str(last['id'])+'&afterMember='+str(last['isMember']).lower()
assert len(all_items)>=20 and len(all_items)==len({r['id'] for r in all_items})
assert [r['isMember'] for r in all_items]==sorted([r['isMember'] for r in all_items],reverse=True)
assert next(r for r in all_items if r['id']==bid)['isMember']
# Scope, slot validation, and consent changes on actual synthetic fixture entities.
booking=next(q for q in customer.call('/workspace/customer/bookings') if q['businessId']==bid)
assert booking['status']=='pending'
# Insert past synthetic appointments in this guarded disposable SQLite test,
# then remove only the rows inserted by this test.
clock=datetime.datetime.now(datetime.timezone(datetime.timedelta(hours=3.5))).date()
with sqlite3.connect(database) as test_db:
    source=test_db.execute("SELECT BusinessId,ServiceId,ClientId,CustomerId FROM DemoBookings WHERE Id=?",(booking['id'],)).fetchone()
    ids=[]
    for offset,start,end in [(-6,'08:00','09:00'),(-7,'08:00','09:00'),(1,'08:00','09:00')]:
        cursor=test_db.execute("INSERT INTO DemoBookings(BusinessId,ServiceId,ClientId,CustomerId,Date,Start,End,Status) VALUES(?,?,?,?,?,?,?,'cancelled')",(*source,(clock+datetime.timedelta(days=offset)).isoformat(),start,end))
        ids.append(cursor.lastrowid)
    test_db.commit()
    try:
        recent=customer.call('/workspace/customer/bookings/recent')
        assert recent['from']==(clock-datetime.timedelta(days=6)).isoformat() and recent['through']==clock.isoformat()
        found={int(r['id']) for r in recent['items']}
        assert ids[0] in found and ids[1] not in found and ids[2] not in found
        assert all(recent['from']<=r['date']<=recent['through'] for r in recent['items'])
        assert ids[0] not in {int(r['id']) for r in pending.call('/workspace/customer/bookings/recent')['items']}
        provider.call('/workspace/customer/bookings/recent',status=403)
        customer.call('/workspace/customer/bookings/recent?page=0',status=400)
    finally:
        test_db.executemany("DELETE FROM DemoBookings WHERE Id=?",[(id,) for id in ids])
        test_db.commit()

customer.call('/workspace/customer/bookings',{'businessId':bid,'serviceId':booking['serviceId'],'date':booking['date'],'start':booking['start'],'end':booking['end']},409)
pending.call('/workspace/customer/relationships/'+relationship['relationshipId']+'/decision',{'state':'granted'},204)
assert any(b['id']==bid for b in pending.call('/workspace/customer/businesses')['businesses'])
pending.call('/workspace/customer/relationships/'+relationship['relationshipId']+'/decision',{'state':'revoked'},204)
pending.call('/workspace/customer/businesses/'+str(bid)+'/booking-options',status=404)

# Simulate a saved manual name edit, then capture state for the next host restart.
db=sqlite3.connect(database)
db.execute("UPDATE LocalAcceptanceAccounts SET DisplayName=? WHERE Mobile=?",("آرمان نوری ویرایش‌شده","+989000004001"))
db.commit()
capture(snapshot)
print('Expanded SQLite upgrade: 14 businesses, 11 fresh customers plus preserved collision, valid memberships/visits/slots, actual paging and API validation passed.')
