import { Component, ViewEncapsulation, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PreviewNav } from '../shared/preview-nav';
import { MobilePageHeader } from '../shared/mobile-page-header';
import { customer, provider } from './preview-screens';
import { ProviderOperationsPreview } from '../provider/provider-operations';
import { ProviderClientsPreview } from '../provider/provider-clients';
import { CustomerBusinessPreview } from '../customer/customer-business';
import { BusinessDirectory } from '../customer/business-directory';
import { customerUnreadContacts } from './preview-state';
import { PreviewSetup } from '../shared/preview-setup';
import { PreviewMessaging } from '../shared/preview-messaging';
import { PreviewProfile } from '../shared/preview-profile';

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
  readonly setupStep=this.role==='provider'?['setup','category','services','schedule'].indexOf(this.key):-1;
  readonly businessQuery=():Record<string,string>=>{const id=this.route.snapshot.queryParamMap.get('business');return this.role==='customer'&&['appointments','reviews','booking'].includes(this.key)&&id?{business:id}:{};};
  readonly backPath=(()=>{
    const parents:Record<string,string> = this.role==='customer'
      ? {home:'/customer',details:'/customer/businesses',appointments:'/customer/details',reviews:'/customer/details',booking:'/customer/appointments',contacts:'/customer/messages',chat:'/customer/messages',edit:'/customer/profile',requests:'/customer/profile',saved:'/customer/profile'}
      : {home:'/provider',onboarding:'/provider',setup:'/provider/onboarding',category:'/provider/setup',services:'/provider/category',schedule:'/provider/profile',visit:'/provider/clients',history:'/provider/clients',recharge:'/provider/wallet',wallet:'/provider/profile',edit:'/provider/profile',contacts:'/provider/messages',chat:'/provider/messages'};
    const from=this.route.snapshot.queryParamMap.get('from');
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
