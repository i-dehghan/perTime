import { Component,inject,signal } from '@angular/core';
import { ActivatedRoute,Router,RouterLink } from '@angular/router';
import { IdentityApi } from '../access/identity-api';
import { WorkspaceApi } from '../live/workspace-api';
import { customer,provider } from '../design-preview/preview-screens';
@Component({selector:'pertime-preview-profile',imports:[RouterLink],templateUrl:'./preview-profile.html'})
export class PreviewProfile {
  private readonly route=inject(ActivatedRoute);private readonly api=inject(WorkspaceApi);private readonly router=inject(Router);
  private readonly identity=inject(IdentityApi);private workspace=false;
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly screen=(this.role==='customer'?customer:provider)[this.key];
  readonly displayName=signal('');readonly maskedMobile=signal('');
  readonly path='/'+this.role;readonly notice=signal('');
  readonly session=signal<'loading'|'ready'|'error'>('loading');
  readonly primaryLinks=this.role==='customer'?[
    {path:'/customer/appointments',label:'درخواست‌ها و نوبت‌های من',icon:'dashboard-square-03.svg'},
    {path:'/customer/businesses',label:'کسب‌وکارهای من',icon:'dashboard-square-03.svg'},
    {path:'/customer/relationships',label:'درخواست‌های ارتباط و رضایت',icon:'add-square.svg'},
  ]:[
    {path:'/provider/edit',label:'اطلاعات کسب‌وکار',icon:'edit-01.svg'},
    {path:'/provider/category',label:'تنظیمات دسته‌بندی',icon:'dashboard-square-03.svg'},
    {path:'/provider/services',label:'تنظیمات خدمات',icon:'dashboard-square-03.svg'},
    {path:'/provider/schedule',label:'ساعات کاری',icon:'edit-01.svg'},
    {path:'/provider/wallet',label:'کیف پول پیامکی',icon:'wallet-02.svg'},
  ];
  readonly secondaryLinks=this.role==='customer'?[
    {path:'/customer/check-in',label:'کد پذیرش من',icon:'add-square.svg'},
    {path:'/customer/notifications',label:'اعلان‌ها و تنظیمات یادآوری',icon:'information-circle.svg'},
  ]:[
    {path:'/provider/check-in',label:'پذیرش مشتری با QR',icon:'add-square.svg'},
    {path:'/provider/relationships',label:'درخواست ارتباط با مشتری',icon:'add-square.svg'},
    {path:'/provider/subscriptions',label:'اشتراک و پلن‌ها',icon:'wallet-02.svg'},
    {path:'/provider/clients',label:'مشتریان',icon:'dashboard-square-03.svg'},
    {path:'/provider/requests',label:'درخواست‌ها',icon:'dashboard-square-03.svg'},
    {path:'/provider/notifications',label:'اعلان‌ها',icon:'information-circle.svg'},
  ];
  constructor(){void this.api.status().then(status=>{this.workspace=status.workspace===true;return this.workspace?this.api.get<{role:string;displayName?:string;maskedMobile?:string}>('/me'):this.identity.me();}).then(u=>{const valid=u.role===this.role;this.session.set(valid?'ready':'error');if(valid){this.displayName.set(u.displayName??'');this.maskedMobile.set(u.maskedMobile??'');}}).catch(()=>this.session.set('error'));}
  async logout(){try{if(this.workspace){await this.api.post('/logout',{});this.api.selectedBusinessId=null;}else await this.identity.logout();this.displayName.set('');this.maskedMobile.set('');this.session.set('error');await this.router.navigate(['/',this.role,'login']);}catch{this.notice.set('خروج ناموفق بود.');}}
}
