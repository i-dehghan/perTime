import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IdentityApi } from '../access/identity-api';
import { OperationsApi, OperationBusiness } from '../live/operations-api';
import { WorkspaceApi, NamedRow } from '../live/workspace-api';

interface CustomerRequest {relationshipId:string;businessId:string;businessName:string;state:string;requestedUtc:string}
interface ProviderRequest {id:string;state:string;mobileHint:string;requestedUtc:string}

@Component({selector:'pertime-consent-panel',imports:[RouterLink],templateUrl:'./consent-panel.html',
 styleUrl:'./consent-panel.scss'})
export class ConsentPanel {
  private readonly route=inject(ActivatedRoute);
  private readonly identity=inject(IdentityApi);
  private readonly api=inject(OperationsApi);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly businesses=signal<{id:string;name:string}[]>([]);
  private readonly workspace=inject(WorkspaceApi); readonly local=signal(false);
  private get<T>(path:string):Promise<T>{return this.local()?this.workspace.get<T>(path):this.api.get<T>(path);}
  private post(path:string,body:object):Promise<unknown>{return this.local()?this.workspace.post(path,body):this.api.post(path,body);}
  private providerPath(){return (this.local()?'/businesses/':'/provider/businesses/')+encodeURIComponent(this.business())+'/relationships';}
  readonly business=signal('');
  readonly customers=signal<CustomerRequest[]>([]);
  readonly providerRequests=signal<ProviderRequest[]>([]);
  readonly mobile=signal('');
  readonly busy=signal(false);
  readonly error=signal('');
  readonly notice=signal('');
  readonly confirming=signal<{id:string;state:'granted'|'rejected'|'revoked'}|null>(null);
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'medium',timeZone:'Asia/Tehran'});
  requestDate(value:string){const d=new Date(value);return Number.isNaN(d.getTime())?'—':this.date.format(d);}
  readonly states:Record<string,string>={pending:'در انتظار تأیید',granted:'تأیید شده',rejected:'رد شده',revoked:'رضایت لغو شد'};
  constructor(){void this.load();}
  async load(){
    if(this.busy())return;this.busy.set(true);this.error.set('');
    try{
      const status=await this.workspace.status();this.local.set(status.localAcceptance===true);
      if((await this.identity.me()).role!==this.role)throw new Error('Role mismatch');
      if(this.role==='customer')this.customers.set(await this.get<CustomerRequest[]>('/customer/relationships'));
      else{const businesses=this.local()?(await this.workspace.get<NamedRow[]>('/businesses')).map(b=>({id:String(b.id),name:b.name})):await this.api.list<OperationBusiness>('/provider/businesses');this.businesses.set(businesses);const requested=this.business()||this.route.snapshot.queryParamMap.get('businessId')||'';this.business.set(businesses.some(b=>b.id===requested)?requested:businesses.length===1?businesses[0].id:'');await this.refreshProvider();}
    }catch{this.error.set('دریافت درخواست‌ها ناموفق بود.');}finally{this.busy.set(false);}
  }
  async select(value:string){if(this.busy())return;this.business.set(value);this.busy.set(true);this.error.set('');try{await this.refreshProvider();}catch{this.error.set('دریافت درخواست‌ها ناموفق بود.');}finally{this.busy.set(false);}}
  private async refreshProvider(){this.providerRequests.set(this.business()?await this.get<ProviderRequest[]>(this.providerPath()):[]);}
  async request(){
    if(this.busy()||!this.business()||!this.mobile().trim())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.post(this.providerPath(),{mobile:this.mobile()});this.mobile.set('');await this.refreshProvider();this.notice.set('درخواست برای تأیید مشتری ثبت شد. پیامک ارسال نشده است.');}
    catch{this.error.set('ثبت درخواست ناموفق بود. شماره را بررسی کنید؛ ارتباط ردشده یا لغوشده دوباره فعال نمی‌شود.');}finally{this.busy.set(false);}
  }
  async decide(){
    const value=this.confirming();if(!value||this.busy())return;
    this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.post('/customer/relationships/'+encodeURIComponent(value.id)+'/decision',{state:value.state});this.customers.set(await this.get<CustomerRequest[]>('/customer/relationships'));this.confirming.set(null);this.notice.set('انتخاب شما ذخیره شد.');}
    catch{this.error.set('ذخیره رضایت ناموفق بود. وضعیت درخواست را بررسی کنید.');}finally{this.busy.set(false);}
  }
}
