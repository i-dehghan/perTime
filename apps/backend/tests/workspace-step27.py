"""Loopback Development demo only; test persisted provider schedule and validation."""
from pathlib import Path
import runpy
fixture=runpy.run_path(str(Path(__file__).with_name('workspace-step25.py')))
call,session=fixture['call'],fixture['session']
provider,customer,admin,anonymous=(fixture[k] for k in ('provider','customer','admin','anonymous'))
bid,other=(fixture[k] for k in ('bid','other'))
path=f'/businesses/{bid}/work-schedule'
base=call(provider,path)
assert len(base['days'])==7 and not any(d['enabled'] for d in base['days'])
days=base['days'];days[0]['enabled']=True;days[0]['second']=True
payload={'days':days,'holidays':['2030-01-01','2030-02-01']}
call(anonymous,path,payload,401)
call(customer,path,payload,403)
call(admin,path,payload,403)
call(provider,'/businesses/2147483647/work-schedule',payload,404)
call(provider,path,{'days':days[:6],'holidays':[]},400)
call(provider,path,{'days':days,'holidays':['2030-02-30']},400)
call(provider,path,{'days':days,'holidays':['2030-01-01']*2},400)
bad=[dict(d) for d in days];bad[0]['start2']='12:00'
call(provider,path,{'days':bad,'holidays':[]},400)
bad=[dict(d,enabled=False) for d in days]
call(provider,path,{'days':bad,'holidays':[]},400)
call(provider,path,payload,204)
second=session();call(second,'/login/provider',{})
assert call(second,path)==payload
assert not any(d['enabled'] for d in call(provider,f'/businesses/{other}/work-schedule')['days'])
updated={'days':days,'holidays':['2030-02-01']}
call(second,path,updated,204)
assert call(provider,path)==updated
print('Step 27 schedule, holiday, rest, role, validation and persistence assertions passed.')
