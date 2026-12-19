import { Component, inject, signal } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom, timeout } from 'rxjs';
type Role = 'customer' | 'provider' | 'admin';
interface Visit { id: number; service: string; date: string; intervalDays: number; nextDue: string; suggestedDue: string; remindersEnabled: boolean }
interface Preference { weekdays: number; enabled: boolean }
@Component({selector:'pertime-live-demo', imports:[FormsModule, RouterLink], templateUrl:'./live-demo.html', styleUrl:'./live-demo.scss'})
export class LiveDemo {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/demo';
  private readonly headers = new HttpHeaders({'X-PerTime-Demo':'1'});
  readonly role = signal<Role | null>(null);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly visits = signal<Visit[]>([]);
  readonly preference = signal<Preference>({weekdays:0,enabled:true});
  readonly days = [{label:'شنبه',bit:64},{label:'یکشنبه',bit:1},{label:'دوشنبه',bit:2},{label:'سه‌شنبه',bit:4},{label:'چهارشنبه',bit:8},{label:'پنجشنبه',bit:16},{label:'جمعه',bit:32}];
  service = '';
  intervalDays = 30;
  // ISO date-only transport; user-facing date is Persian.
  readonly today = new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Tehran',year:'numeric',month:'2-digit',day:'2-digit'}).formatToParts(new Date());
  readonly isoToday = ['year','month','day'].map(k=>this.today.find(p=>p.type===k)?.value ?? '').join('-');
  constructor(){ void this.run(async()=>{ const me = await firstValueFrom(this.http.get<{role:Role}>(this.base+'/me').pipe(timeout(8000))); this.role.set(me.role); await this.refresh(); },true); }
  async run(action:()=>Promise<void>, initial=false):Promise<void>{
    if(this.busy()) return; this.busy.set(true); this.error.set('');
    try{await action();}catch(e){if(!initial || (e as {status?:number}).status!==401) this.error.set('ارتباط یا عملیات ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}
  }
  async login(role:Role){await this.run(async()=>{await firstValueFrom(this.http.post(this.base+'/login/'+role,{}, {headers:this.headers}).pipe(timeout(8000)));this.role.set(role);this.visits.set([]);await this.refresh();});}
  async refresh(){const [visits,pref]=await Promise.all([firstValueFrom(this.http.get<Visit[]>(this.base+'/visits').pipe(timeout(8000))),firstValueFrom(this.http.get<Preference>(this.base+'/preference').pipe(timeout(8000)))]);this.visits.set(visits);this.preference.set(pref);}
  async saveVisit(){await this.run(async()=>{await firstValueFrom(this.http.post(this.base+'/visits',{service:this.service,date:this.isoToday,intervalDays:this.intervalDays},{headers:this.headers}).pipe(timeout(8000)));this.service='';await this.refresh();});}
  selected(bit:number){return (this.preference().weekdays & bit)!==0;}
  async reload(){await this.run(()=>this.refresh());}
  toggle(bit:number){this.preference.update(p=>({...p,weekdays:p.weekdays ^ bit}));}
  toggleEnabled(){this.preference.update(p=>({...p,enabled:!p.enabled}));}
  async savePreference(){await this.run(async()=>{await firstValueFrom(this.http.put(this.base+'/preference',this.preference(),{headers:this.headers}).pipe(timeout(8000)));await this.refresh();});}
  async logout(){await this.run(async()=>{await firstValueFrom(this.http.post(this.base+'/logout',{}, {headers:this.headers}).pipe(timeout(8000)));this.role.set(null);this.visits.set([]);});}
  date(value:string){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long',timeZone:'UTC'}).format(new Date(value+'T12:00:00Z'));}
}
