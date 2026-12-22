import { safeCsvCell } from './csv-export';
import { Component,computed,inject,signal } from '@angular/core';
import { ActivatedRoute,RouterLink } from '@angular/router';
import { FormControl,ReactiveFormsModule } from '@angular/forms';
import { SupportPanel } from '../shared/support-panel';
import { OperationsApi } from '../live/operations-api';
import { WalletPanel } from '../shared/wallet-panel';
import { SubscriptionPanel } from '../shared/subscription-panel';
import { IdentityApi } from '../access/identity-api';
import { WorkspaceApi,NamedRow,FieldDefinition } from '../live/workspace-api';
import { splitOptions } from '../shared/preview-catalog-model';
import { parseDay,jalaliFormat } from '../design-preview/jalali-date';
type AdminId=number|string;
interface AdminCategory{id:AdminId;name:string;parentId?:AdminId|null;defaultIntervalDays?:number|null;}
interface AdminField{id:AdminId;categoryId:AdminId;label:string;type:string;required:boolean;options:string[];}
interface Row{id:number|string;name:string;detail:string;status:string;date:string}
interface AdminBusiness extends Row {categoryId:AdminId|null;categoryName:string;ownerName:string;ownerHint:string;province:string;city:string;address:string;activeServices:number}
interface BusinessData {id:AdminId;name:string;categoryId:AdminId|null;categoryName:string;ownerName:string;ownerHint:string;province:string;city:string;address:string;status:string;activeServices:number}
interface Series{date:string;visits:number;bookings:number}
interface Count{label:string;total:number}
interface FinancialReport{from:string;through:string;asOfUtc:string;walletBalanceRial:string;reservedRial:string;availableRial:string;smsSettledRial:string;currentTariffRial:string|null;verifiedFunding:{gateway:string;purpose:string;count:number;amountRial:string}[];smsStates:{state:string;count:number}[];smsAttemptCount:number;smsRows:{id:string;business:string;state:string;chargeRial:string;createdUtc:string;completedUtc:string|null;lastStatusCode:number|null}[];page:number;size:number;}
interface Summary{customers:number;businesses:number;visits:number;bookings:number;series:Series[];statuses:Count[];cities:Count[];recent:Row[]}
@Component({selector:'pertime-admin-panel',imports:[RouterLink,ReactiveFormsModule,SubscriptionPanel,WalletPanel,SupportPanel],templateUrl:'./admin-panel.html',styleUrl:'./admin-panel.scss'})
export class AdminPanel {
 private readonly api=inject(WorkspaceApi);private readonly operations=inject(OperationsApi);private readonly identity=inject(IdentityApi);readonly production=signal(false);readonly localAcceptance=signal(false);readonly verified=signal(false);readonly adminName=signal('');
 private readonly route=inject(ActivatedRoute);readonly key=this.route.snapshot.data['screen'] as string;
 readonly pages=[{key:'dashboard',title:'داشبورد',icon:'home'},{key:'users',title:'مشتریان',icon:'users'},{key:'businesses',title:'کسب‌وکارها',icon:'features'},{key:'categories',title:'دسته‌بندی‌ها',icon:'features'},{key:'services',title:'خدمات',icon:'features'},{key:'fields',title:'فیلدهای اختصاصی',icon:'settings'},{key:'visits',title:'مراجعات',icon:'calendar'},{key:'bookings',title:'نوبت‌ها',icon:'calendar'},{key:'notifications',title:'اعلان‌ها',icon:'features'},{key:'settings',title:'تنظیمات یادآوری',icon:'settings'},{key:'subscriptions',title:'اشتراک و پلن‌ها',icon:'settings'},{key:'wallets',title:'کیف پول پیامکی',icon:'features'},{key:'financial-report',title:'گزارش مالی و پیامک',icon:'features'},{key:'support',title:'پشتیبانی',icon:'features'}];
 readonly title=this.pages.find(p=>p.key===this.key)?.title??'پنل مدیریت';
 readonly state=signal<'loading'|'login'|'ready'|'error'>('loading');readonly busy=signal(false);readonly error=signal('');readonly notice=signal('');
 readonly businesses=signal<AdminBusiness[]>([]);readonly businessName=new FormControl('',{nonNullable:true});readonly ownerMobile=new FormControl('',{nonNullable:true});readonly province=new FormControl('',{nonNullable:true});readonly city=new FormControl('',{nonNullable:true});readonly address=new FormControl('',{nonNullable:true});
 readonly shownBusinesses=computed(()=>this.businesses().filter(r=>this.search([r.name,r.city,r.categoryName,r.ownerName,r.ownerHint].join(' '))));
 readonly financial=signal<FinancialReport|null>(null);readonly reportDays=new FormControl(30,{nonNullable:true});readonly reportPage=signal(1);
 readonly summary=signal<Summary|null>(null);readonly records=signal<Row[]>([]);readonly categories=signal<AdminCategory[]>([]);readonly fields=signal<AdminField[]>([]);
 readonly query=signal('');readonly navQuery=signal('');readonly nav=computed(()=>this.pages.filter(p=>p.title.includes(this.navQuery())));
 readonly search=(text:string)=>text.includes(this.query().trim());readonly visible=computed(()=>this.records().filter(r=>this.search(r.name+' '+r.detail+' '+r.status)));
 readonly shownCategories=computed(()=>this.categories().filter(r=>this.search(r.name)));readonly shownFields=computed(()=>this.fields().filter(r=>this.search(r.label)));
 readonly editing=signal<number|string|null>(null);readonly name=new FormControl('',{nonNullable:true});readonly parent=new FormControl('',{nonNullable:true});readonly defaultInterval=new FormControl<number|null>(null);readonly category=new FormControl('',{nonNullable:true});readonly type=new FormControl('text',{nonNullable:true});readonly required=new FormControl(false,{nonNullable:true});readonly options=new FormControl('',{nonNullable:true});readonly interval=new FormControl(30,{nonNullable:true});readonly days=new FormControl<number|null>(3);
 readonly number=new Intl.NumberFormat('fa-IR');readonly status:Record<string,string>={pending:'در انتظار',accepted:'تأیید شده',rejected:'رد شده',cancelled:'لغو شده',registered:'ثبت شده',incomplete:'ناقص',customer:'مشتری',created:'درخواست جدید',rescheduled:'تغییر نوبت',due:'موعد مراجعه',recurring_due:'یادآوری دوره‌ای',unread:'خوانده نشده',read:'خوانده شده'};
 constructor(){if(this.key==='fields'){this.category.setValue(this.route.snapshot.queryParamMap.get('categoryId')??'');}void this.load();}
 link(key:string){return key==='dashboard'?'/admin':'/admin/'+key;}
 date(v:string){const d=parseDay(v);return d?jalaliFormat.format(d):'—';}
 label(v:string){return this.status[v]??v;}
 categoryName(id:AdminId){return this.categories().find(c=>c.id===id)?.name??'—';}
 async load(){if(this.busy())return;this.busy.set(true);this.error.set('');try{const status=await this.api.status();this.localAcceptance.set(status.localAcceptance===true);if(!status.workspace){this.production.set(true);try{const me=await this.identity.me();this.verified.set(me.role==='admin');this.adminName.set(this.verified()?me.displayName??'':'');}catch{this.verified.set(false);}const supported=['dashboard','users','businesses','services','visits','bookings','notifications','subscriptions','wallets','support','financial-report','categories','fields','settings'].includes(this.key);
      this.state.set(this.verified()&&supported?'ready':this.verified()?'error':'login');
      if(this.verified()&&supported)await this.refresh();
      else {this.clearPrivateResults();if(this.verified())this.error.set('دسترسی مدیر تأیید شد؛ این بخش مدیریتی هنوز فعال نیست.');}return;}try{const me=await this.api.get<{role:string;displayName?:string}>('/me');this.verified.set(me.role==='admin');this.adminName.set(me.role==='admin'?me.displayName??'':'');if(me.role!=='admin'){this.state.set('login');return;}}catch{this.state.set('login');return;}this.state.set('ready');await this.refresh();}catch{this.verified.set(false);this.clearPrivateResults();this.state.set('error');this.error.set('ارتباط با سرور برقرار نشد.');}finally{this.busy.set(false);}}
 async logout(){if(this.busy())return;this.busy.set(true);try{await this.identity.logout();this.verified.set(false);this.clearPrivateResults();this.state.set('login');this.error.set('');}catch{this.error.set('خروج ناموفق بود.');}finally{this.busy.set(false);}}
 private clearPrivateResults(){this.adminName.set('');this.summary.set(null);this.financial.set(null);this.records.set([]);this.businesses.set([]);this.categories.set([]);this.fields.set([]);this.reset();this.category.setValue('');this.days.setValue(null);this.notice.set('');}
 private async refresh(){if(['subscriptions','wallets','support'].includes(this.key))return;
    if(this.production()){
      if(this.key==='dashboard')this.summary.set(await this.operations.get<Summary>('/admin/summary'));
      else if(this.key==='financial-report')this.financial.set(await this.operations.get<FinancialReport>('/admin/financial-report?days='+this.reportDays.value+'&page='+this.reportPage()+'&size=25'));
      else if(this.key==='businesses'){
        const [rows,categories]=await Promise.all([this.operations.list<BusinessData>('/admin/businesses'),this.operations.get<AdminCategory[]>('/admin/categories')]);
        this.setBusinessRows(rows,categories);
      }
      else if(this.key==='categories'||this.key==='fields'){this.categories.set(await this.operations.get<AdminCategory[]>('/admin/categories'));if(this.key==='fields')this.fields.set(await this.operations.get<AdminField[]>('/admin/fields'));}
      else if(this.key==='settings')this.days.setValue((await this.operations.get<{days:number|null}>('/admin/reminder-default')).days);
      else this.records.set(await this.operations.list<Row>('/admin/records/'+this.key));
      return;
    }
    if(this.key==='financial-report')return;
    if(this.key==='businesses'&&this.localAcceptance()){const [rows,categories]=await Promise.all([this.api.get<BusinessData[]>('/admin/businesses'),this.api.get<NamedRow[]>('/categories')]);this.setBusinessRows(rows,categories);}else if(this.key==='dashboard')this.summary.set(await this.api.get<Summary>('/admin/summary'));else if(this.key==='categories'||this.key==='fields'){this.categories.set(await this.api.get<NamedRow[]>('/categories'));if(this.key==='fields')this.fields.set(await this.api.get<FieldDefinition[]>('/fields'));}else if(this.key==='settings'){this.days.setValue((await this.api.get<{days:number}>('/admin/reminder-default')).days);}else this.records.set(await this.api.get<Row[]>('/admin/records/'+this.key));}
 async changeReport(page:number){if(this.busy()||page<1||page>10000)return;this.reportPage.set(page);this.financial.set(null);await this.load();}
 money(value:string){return this.number.format(BigInt(value))+' ریال';}
 reportDate(value:string){return new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeStyle:'short',timeZone:'Asia/Tehran'}).format(new Date(value));}
 smsState(value:string){return ({sending:'در حال ارسال',unknown:'نیازمند بررسی',accepted:'پذیرفته‌شده توسط سرویس پیامک'} as Record<string,string>)[value]??value;}
 gateway(value:string){return value==='pertime-sandbox'?'درگاه آزمایشی پرتایم':value;}
 exportFinancial(){const f=this.financial();if(!f)return;
   const rows:(string|number)[][]=[['از',f.from,'تا',f.through,'زمان دریافت',f.asOfUtc],['شاخص','مبلغ (ریال)'],['مانده کل',f.walletBalanceRial],['وجه مسدود',f.reservedRial],['قابل استفاده',f.availableRial],['کسر قطعی پیامک در بازه',f.smsSettledRial],['تعرفه فعلی',f.currentTariffRial??'تعریف نشده'],['درگاه','نوع','تعداد','مبلغ (ریال)'],...f.verifiedFunding.map(r=>[this.gateway(r.gateway),r.purpose==='wallet'?'شارژ کیف پول':'خرید اشتراک',r.count,r.amountRial]),['وضعیت پیامک','تعداد'],...f.smsStates.map(r=>[this.smsState(r.state),r.count])];
   const csv='\ufeff'+rows.map(r=>r.map(safeCsvCell).join(',')).join('\n');const url=URL.createObjectURL(new Blob([csv],{type:'text/csv;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='pertime-financial-'+f.from+'-'+f.through+'.csv';a.click();URL.revokeObjectURL(url);
 }
 private setBusinessRows(rows:BusinessData[],categories:AdminCategory[]){
   this.categories.set(categories);
   const mapped=rows.map(r=>({...r,detail:r.city,date:''}));
   this.businesses.set(mapped);this.records.set(mapped);
 }
 async mutate(path:string,body:object){if(this.busy()||this.state()!=='ready')return;this.busy.set(true);this.error.set('');this.notice.set('');try{if(this.production())await this.operations.post(path.startsWith('/admin/')?path:'/admin'+path,body);else await this.api.post(path,body);await this.refresh();this.reset();this.notice.set('تغییرات ذخیره شد.');}catch(error){const status=(error as {status?:number})?.status;this.error.set(this.key==='businesses'&&status===404?'شماره باید متعلق به خدمات‌دهنده‌ای باشد که قبلاً وارد پنل کسب‌وکار شده است.':this.key==='businesses'&&status===409?'نام تکراری یا تغییر دسته‌بندی ناسازگار با خدمات ثبت‌شده است.':'ذخیره ناموفق بود؛ مقادیر و ارتباط سرور را بررسی کنید.');}finally{this.busy.set(false);}}
 reset(){this.editing.set(null);if(this.key==='businesses'){this.businessName.reset();this.ownerMobile.reset();this.province.reset();this.city.reset();this.address.reset();this.category.reset();}this.name.setValue('');this.parent.setValue('');this.defaultInterval.setValue(null);this.options.setValue('');this.required.setValue(false);}
 editCategory(r:AdminCategory){this.editing.set(r.id);this.name.setValue(r.name);this.parent.setValue(r.parentId==null?'':String(r.parentId));this.defaultInterval.setValue(r.defaultIntervalDays??null);}
 editField(r:AdminField){this.editing.set(r.id);this.name.setValue(r.label);this.category.setValue(String(r.categoryId));this.type.setValue(r.type);this.required.setValue(r.required);this.options.setValue(r.options.join('، '));}
 editBusiness(r:AdminBusiness){this.editing.set(r.id);this.businessName.setValue(r.name);this.category.setValue(r.categoryId==null?'':String(r.categoryId));this.ownerMobile.setValue('');this.province.setValue(r.province);this.city.setValue(r.city);this.address.setValue(r.address);}
 saveBusiness(){const name=this.businessName.value.trim(),categoryId=this.production()?this.category.value:Number(this.category.value),ownerMobile=this.ownerMobile.value.trim(),id=this.editing();
   if(!name||!categoryId||(id===null&&!ownerMobile)){this.error.set('نام، دسته‌بندی و شماره خدمات‌دهنده را مشخص کنید.');return;}
   void this.mutate(id===null?'/admin/businesses':'/admin/businesses/'+id,{name,categoryId,ownerMobile:id===null?ownerMobile:null,province:this.province.value.trim(),city:this.city.value.trim(),address:this.address.value.trim()});}
 editService(r:Row){this.editing.set(r.id);this.name.setValue(r.name);this.interval.setValue(Number(r.status));}
 saveCategory(){const name=this.name.value.trim(),days=this.defaultInterval.value;if(!name)return;
    if(this.production()&&days!==null&&(!Number.isInteger(days)||days<1||days>3650)){this.error.set('تناوب پیش‌فرض معتبر نیست.');return;}
    const body=this.production()?{name,parentId:this.parent.value||null,defaultIntervalDays:days,updateDetails:true}:{name};
    void this.mutate(this.editing()===null?'/categories':'/admin/categories/'+this.editing(),body);}
 saveField(){const label=this.name.value.trim(),options=this.type.value==='select'?splitOptions(this.options.value):[],categoryId=this.production()?this.category.value:Number(this.category.value);if(!label||!categoryId)return;void this.mutate(this.editing()===null?'/fields':'/admin/fields/'+this.editing(),{label,categoryId,type:this.type.value,required:this.required.value,options});}
 saveService(){if(this.editing()!==null&&this.name.value.trim()&&this.interval.value>=1&&this.interval.value<=3650)void this.mutate('/admin/services/'+this.editing(),{name:this.name.value.trim(),intervalDays:this.interval.value});}
 saveSettings(){const days=this.days.value;if(days!==null&&Number.isInteger(days)&&days>=1&&days<=30)void this.mutate('/admin/reminder-default',{days});}
 readonly metrics=computed(()=>{const s=this.summary();return s?[{label:'مشتریان ثبت‌شده',value:s.customers,icon:'metric-users',key:'users'},{label:'کسب‌وکارها',value:s.businesses,icon:'metric-features',key:'businesses'},{label:'مراجعات',value:s.visits,icon:'views',key:'visits'},{label:'درخواست‌های نوبت',value:s.bookings,icon:'signups',key:'bookings'}]:[];});
 readonly donutGradient=computed(()=>{const s=this.summary();if(!s?.bookings)return '#26314f';const colors:Record<string,string>={pending:'#cb3cff',accepted:'#00c2ff',rejected:'#7e89ac',cancelled:'#7f25fb'};let offset=0;const segments=s.statuses.map(c=>{const start=offset;offset+=180*c.total/s.bookings;return (colors[c.label]??'#aeb9e1')+' '+start+'deg '+offset+'deg';});return 'conic-gradient(from 270deg at 50% 100%,'+segments.join(',')+',transparent 180deg)';});
 readonly maxValue=computed(()=>Math.max(1,...(this.summary()?.series??[]).flatMap(d=>[d.visits,d.bookings])));
 points(kind:'visits'|'bookings'){const arr=this.summary()?.series??[];return arr.map((d,i)=>`${20+i*100},${190-d[kind]/this.maxValue()*155}`).join(' ');}
 percent(n:number,total:number){return total?Math.round(n/total*100):0;}
 export(){const rows:Row[]=this.key==='dashboard'?this.summary()?.recent??[]:this.key==='categories'?this.shownCategories().map(r=>({id:r.id,name:r.name,detail:'',status:'',date:''})):this.key==='fields'?this.shownFields().map(r=>({id:r.id,name:r.label,detail:this.categoryName(r.categoryId),status:r.type,date:''})):this.visible();const csv='\ufeff'+['شناسه,عنوان,کسب‌وکار,وضعیت,تاریخ',...rows.map(r=>[r.id,r.name,r.detail,this.label(r.status),r.date].map(safeCsvCell).join(','))].join('\n');const url=URL.createObjectURL(new Blob([csv],{type:'text/csv;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='pertime-'+this.key+'.csv';a.click();URL.revokeObjectURL(url);}
}
