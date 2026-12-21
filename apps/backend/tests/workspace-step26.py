"""Run against disposable loopback Development demo only; uses Step 25 synthetic fixture."""
from datetime import date, timedelta
from pathlib import Path
import runpy

fixture = runpy.run_path(str(Path(__file__).with_name('workspace-step25.py')))
call, session = fixture['call'], fixture['session']
customer, provider, anonymous = fixture['customer'], fixture['provider'], fixture['anonymous']
bid, other, vid, hidden = (fixture[k] for k in ('bid','other','vid','hidden'))
route = '/customer/businesses'
preferences = f'{route}/{bid}/weekdays'
override = f'/customer/visits/{vid}/due-date'
def row(opener=customer):
    return next(v for v in call(opener,route)['visits'] if v['id']==vid)

baseline = row()
assert baseline['nextDate']==baseline['suggestedDue']==baseline['effectiveDue']
assert baseline['customerOverride'] is None
natural = date.fromisoformat(baseline['nextDate'])
wanted = natural + timedelta(days=2)
bit = (wanted.weekday()+1)%7  # .NET Sunday=0
call(anonymous,preferences,{'weekdays':1},401)
call(provider,preferences,{'weekdays':1},403)
call(customer,preferences,{},400)
call(customer,preferences,{'weekdays':128},400)
call(customer,f'{route}/{other}/weekdays',{'weekdays':1},404)
call(customer,preferences,{'weekdays':1<<bit},204)
assert row()['suggestedDue']==wanted.isoformat() and row()['effectiveDue']==wanted.isoformat()
assert row()['nextDate']==baseline['nextDate'] and row()['baseDue']==baseline['baseDue']
manual = wanted+timedelta(days=3)
call(provider,override,{'overrideDate':manual.isoformat()},403)
call(customer,f'/customer/visits/{hidden}/due-date',{'overrideDate':manual.isoformat()},404)
call(customer,override,{'overrideDate':baseline['date']},400)
call(customer,override,{'overrideDate':manual.isoformat()},204)
second = session(); call(second,'/login/customer',{})
assert row(second)['customerOverride']==manual.isoformat() and row(second)['effectiveDue']==manual.isoformat()
assert next(b for b in call(second,route)['businesses'] if b['id']==bid)['weekdays']==1<<bit
call(second,override,{'overrideDate':None},204)
assert row()['effectiveDue']==wanted.isoformat() and row()['customerOverride'] is None
call(second,preferences,{'weekdays':0},204)
assert row()['effectiveDue']==baseline['nextDate']
print('Step 26 due-date preference, override, reset, persistence and isolation assertions passed.')
