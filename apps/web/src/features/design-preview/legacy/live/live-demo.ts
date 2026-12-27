import { WorkspaceApi, type NamedRow, type ServiceRow } from '../../../shared/infrastructure/workspace-api';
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
  private readonly catalog = inject(WorkspaceApi);
  readonly categories=signal<NamedRow[]>([]);
  readonly businesses=signal<NamedRow[]>([]);
  readonly clients=signal<NamedRow[]>([]);
  readonly services=signal<ServiceRow[]>([]);
  readonly businessId=signal<number|null>(null);
  categoryName=''; businessName=''; clientName=''; serviceName=''; categoryId:number|null=null; serviceInterval=30;
  readonly saved=signal('');
  private clearCatalog(){this.categories.set([]);this.businesses.set([]);this.clients.set([]);this.services.set([]);this.businessId.set(null);this.categoryId=null;this.categoryName='';this.businessName='';this.clientName='';this.serviceName='';this.serviceInterval=30;}
  private async refreshCatalog(){
    const role=this.role();
    if(role!=='admin'&&role!=='provider')return;
    this.categories.set(await this.catalog.get<NamedRow[]>('/categories'));
    if(role==='provider'){
      const rows=await this.catalog.get<NamedRow[]>('/businesses');this.businesses.set(rows);
      const id=this.businessId();await this.loadBusiness(rows.some(r=>r.id===id)?id:rows[0]?.id??null);
    }
  }
  private async loadBusiness(id:number|null){this.businessId.set(id);this.clients.set([]);this.services.set([]);if(id===null)return;
    const [clients,services]=await Promise.all([this.catalog.get<NamedRow[]>(`/businesses/${id}/clients`),this.catalog.get<ServiceRow[]>(`/businesses/${id}/services`)]);this.clients.set(clients);this.services.set(services);
  }
  async chooseBusiness(id:number|null){await this.run(()=>this.loadBusiness(id));}
  async addCategory(){await this.run(async()=>{await this.catalog.post('/categories',{name:this.categoryName.trim()});this.categoryName='';this.saved.set('درخواست ثبت دسته‌بندی موفق بود.');await this.refreshCatalog();});}
  async addBusiness(){await this.run(async()=>{await this.catalog.post('/businesses',{name:this.businessName.trim()});this.businessName='';this.saved.set('کسب‌وکار ثبت شد.');await this.refreshCatalog();});}
  async addClient(){const id=this.businessId();if(id===null)return;await this.run(async()=>{await this.catalog.post(`/businesses/${id}/clients`,{name:this.clientName.trim()});this.clientName='';this.saved.set('مشتری نمونه ثبت شد.');await this.loadBusiness(id);});}
  async addService(){const id=this.businessId();if(id===null||this.categoryId===null||!Number.isInteger(this.serviceInterval)||this.serviceInterval<1||this.serviceInterval>3650)return;await this.run(async()=>{await this.catalog.post(`/businesses/${id}/services`,{name:this.serviceName.trim(),categoryId:this.categoryId,intervalDays:this.serviceInterval});this.serviceName='';this.saved.set('خدمت ثبت شد.');await this.loadBusiness(id);});}
  categoryLabel(id:number){return this.categories().find(c=>c.id===id)?.name??'—';}
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/workspace';
  private readonly headers = new HttpHeaders({'X-PerTime-Workspace':'1'});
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
    if(this.busy()) return; this.busy.set(true); this.error.set(''); this.saved.set('');
    try{await action();}catch(e){if(!initial || (e as {status?:number}).status!==401) this.error.set('ارتباط یا عملیات ناموفق بود. دوباره تلاش کنید.');}finally{this.busy.set(false);}
  }
  async login(role:Role){await this.run(async()=>{await firstValueFrom(this.http.post(this.base+'/login/'+role,{}, {headers:this.headers}).pipe(timeout(8000)));this.clearCatalog();this.role.set(role);this.visits.set([]);await this.refresh();});}
  async refresh(){const [visits,pref]=await Promise.all([firstValueFrom(this.http.get<Visit[]>(this.base+'/visits').pipe(timeout(8000))),firstValueFrom(this.http.get<Preference>(this.base+'/preference').pipe(timeout(8000)))]);this.visits.set(visits);this.preference.set(pref);await this.refreshCatalog();}
  async saveVisit(){await this.run(async()=>{await firstValueFrom(this.http.post(this.base+'/visits',{service:this.service,date:this.isoToday,intervalDays:this.intervalDays},{headers:this.headers}).pipe(timeout(8000)));this.service='';await this.refresh();});}
  selected(bit:number){return (this.preference().weekdays & bit)!==0;}
  async reload(){await this.run(()=>this.refresh());}
  toggle(bit:number){this.preference.update(p=>({...p,weekdays:p.weekdays ^ bit}));}
  toggleEnabled(){this.preference.update(p=>({...p,enabled:!p.enabled}));}
  async savePreference(){await this.run(async()=>{await firstValueFrom(this.http.put(this.base+'/preference',this.preference(),{headers:this.headers}).pipe(timeout(8000)));await this.refresh();});}
  async logout(){await this.run(async()=>{await firstValueFrom(this.http.post(this.base+'/logout',{}, {headers:this.headers}).pipe(timeout(8000)));this.role.set(null);this.visits.set([]);this.clearCatalog();});}
  date(value:string){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long',timeZone:'UTC'}).format(new Date(value+'T12:00:00Z'));}
}
