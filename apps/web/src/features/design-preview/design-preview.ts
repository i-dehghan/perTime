import { Component, ViewEncapsulation, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PreviewNav } from '../shared/ui/preview-nav';
import { MobilePageHeader } from '../shared/ui/mobile-page-header';
import { customer, provider } from './preview-screens';
import { ProviderOperationsPreview } from '../provider/ui/provider-operations';
import { ProviderClientsPreview } from '../provider/ui/provider-clients';
import { CustomerBusinessPreview } from '../customer/ui/customer-business';
import { BusinessDirectory } from '../customer/ui/business-directory';
import { customerUnreadContacts } from './preview-state';
import { PreviewSetup } from '../provider/ui/preview-setup';
import { PreviewMessaging } from '../shared/preview-messaging';
import { PreviewProfile } from '../access/ui/preview-profile';

@Component({selector:'pertime-design-preview',imports:[RouterLink,PreviewNav,MobilePageHeader,ProviderOperationsPreview,ProviderClientsPreview,CustomerBusinessPreview,BusinessDirectory,PreviewSetup,PreviewMessaging,PreviewProfile],templateUrl:'./design-preview.html',styleUrl:'./design-preview.scss',encapsulation:ViewEncapsulation.None})
export class DesignPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly unread=customerUnreadContacts;
  readonly topLevel=['home','businesses','profile','requests','clients'].includes(this.key);
  readonly branded=['home','businesses','profile','requests'].includes(this.key);
  readonly setupStep=this.role==='provider'&&(this.key==='setup'||this.route.snapshot.queryParamMap.get('from')==='setup')?['setup','category','services','schedule'].indexOf(this.key):-1;
  readonly landing=this.role==='provider'&&this.key==='onboarding';
  readonly businessQuery=():Record<string,string>=>{
    const params=this.route.snapshot.queryParamMap;
    const id=params.get('business');
    if(this.role==='customer')return ['appointments','reviews','booking'].includes(this.key)&&id?{business:id}:{};
    const businessId=params.get('businessId');
    const from=params.get('from');
    if(this.backPath==='/provider/profile'||this.backPath==='/provider/home')return {};
    return {...(businessId?{businessId}:{}),...(from==='setup'?{from}: {})};
  };
  readonly backPath=(()=>{
    const parents:Record<string,string> = this.role==='customer'
      ? {home:'/customer',details:'/customer/businesses',appointments:'/customer/details',reviews:'/customer/details',booking:'/customer/appointments',contacts:'/customer/messages',chat:'/customer/messages',edit:'/customer/profile',requests:'/customer/profile',saved:'/customer/profile'}
      : {home:'/provider/home',onboarding:'/',setup:'/provider/home',category:'/provider/profile',services:'/provider/profile',schedule:'/provider/profile',visit:'/provider/clients',history:'/provider/clients',recharge:'/provider/wallet',wallet:'/provider/profile',edit:'/provider/profile',contacts:'/provider/messages',chat:'/provider/messages'};
    const from=this.route.snapshot.queryParamMap.get('from');
    if(this.role==='provider'&&this.key==='services'&&from==='category')return '/provider/category';
    if(this.role==='provider'&&from==='setup'){
      if(this.key==='category')return '/provider/setup';
      if(this.key==='services')return '/provider/category';
      if(this.key==='schedule')return '/provider/services';
    }
    if(this.role==='customer'&&this.key==='appointments'&&!this.route.snapshot.queryParamMap.get('business'))return '/customer/profile';
    if(this.role==='customer'&&this.key==='details'&&(from==='saved'||from==='home'))return '/customer/'+from;
    return parents[this.key]??this.path+'/home';
  })();
  readonly activeTab=(()=>{
    const parents:Record<string,string>=this.role==='customer'?{details:'businesses',appointments:'businesses',reviews:'businesses',booking:'businesses',contacts:'messages',chat:'messages',edit:'profile',requests:'profile',saved:'profile'}:{clients:'home',visit:'home',history:'home',contacts:'messages',chat:'messages',edit:'profile',wallet:'profile',recharge:'profile',schedule:'profile'};
    return parents[this.key]??this.key;
  })();
}
export { FrameGallery } from './frame-gallery';
