"""Loopback Development only: database-backed admin reporting and catalog management."""
from pathlib import Path
import runpy
fixture=runpy.run_path(str(Path(__file__).with_name('workspace-step25.py')))
call=fixture['call'];admin,customer,provider,anonymous=(fixture[k] for k in ('admin','customer','provider','anonymous'))
bid,cid,sid,fid=(fixture[k] for k in ('bid','cid','sid','fid'))
for path in ('/admin/summary','/admin/records/users','/admin/reminder-default'):
    call(anonymous,path,expected=401);call(customer,path,expected=403);call(provider,path,expected=403)
summary=call(admin,'/admin/summary')
assert summary['businesses']>=2 and summary['visits']>=3 and summary['customers']>=3 and len(summary['series'])==7
businesses=call(admin,'/admin/records/businesses')
assert any(x['id']==bid for x in businesses)
assert any(x['id']==sid for x in call(admin,'/admin/records/services'))
call(admin,'/admin/records/unknown',expected=404)
name='Updated category '+fixture['suffix']
call(provider,f'/admin/categories/{cid}',{'name':name},403)
call(admin,f'/admin/categories/{cid}',{'name':name},204)
assert next(c for c in call(provider,'/categories') if c['id']==cid)['name']==name
call(admin,f'/admin/fields/{fid}',{'label':'Updated field','required':False,'options':[]},204)
assert next(f for f in call(provider,'/fields') if f['id']==fid)['label']=='Updated field'
assert next(v for v in call(customer,'/customer/businesses')['visits'] if v['id']==fixture['vid'])['customFields'][0]['label']=='Test25 field'
call(admin,f'/admin/services/{sid}',{'name':'Updated service','intervalDays':45},204)
assert next(s for s in call(provider,fixture['path']+'/services') if s['id']==sid)['intervalDays']==45
call(admin,'/admin/reminder-default',{'days':0},400)
call(admin,'/admin/reminder-default',{'days':5},204)
assert call(admin,'/admin/reminder-default')['days']==5
assert call(customer,'/customer/reminder-preferences')['days']==5
call(customer,'/customer/reminder-preferences',{'enabled':True,'days':2},204)
call(admin,'/admin/reminder-default',{'days':6},204)
assert call(customer,'/customer/reminder-preferences')['days']==2
print('Step 30 admin summary, records, permission, catalog edits and reminder default tests passed.')
