import { Component, ViewEncapsulation, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PreviewNav } from '../shared/preview-nav';
import { customer, provider } from './preview-screens';
import { ProviderOperationsPreview } from '../provider/provider-operations';
import { ProviderClientsPreview } from '../provider/provider-clients';
import { CustomerBusinessPreview } from '../customer/customer-business';
import { PreviewSetup } from '../shared/preview-setup';
import { PreviewMessaging } from '../shared/preview-messaging';
import { PreviewProfile } from '../shared/preview-profile';

@Component({selector:'pertime-design-preview',imports:[RouterLink,PreviewNav,ProviderOperationsPreview,ProviderClientsPreview,CustomerBusinessPreview,PreviewSetup,PreviewMessaging,PreviewProfile],templateUrl:'./design-preview.html',styleUrl:'./design-preview.scss',encapsulation:ViewEncapsulation.None})
export class DesignPreview {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly backPath=(()=>{
    const parents:Record<string,string> = this.role==='customer'
      ? {home:'/customer',details:'/customer/businesses',appointments:'/customer/details',reviews:'/customer/details',booking:'/customer/appointments',contacts:'/customer/messages',chat:'/customer/messages',edit:'/customer/profile',requests:'/customer/profile',saved:'/customer/profile'}
      : {home:'/provider',onboarding:'/provider',setup:'/provider/onboarding',category:'/provider/setup',services:'/provider/category',schedule:'/provider/profile',visit:'/provider/clients',history:'/provider/clients',recharge:'/provider/wallet',wallet:'/provider/profile',edit:'/provider/profile',contacts:'/provider/messages',chat:'/provider/messages'};
    return parents[this.key]??this.path+'/home';
  })();
  readonly activeTab=(()=>{
    const parents:Record<string,string>=this.role==='customer'?{details:'businesses',appointments:'businesses',reviews:'businesses',booking:'businesses',contacts:'messages',chat:'messages',edit:'profile',requests:'profile',saved:'profile'}:{visit:'clients',history:'clients',contacts:'messages',chat:'messages',edit:'profile',wallet:'profile',recharge:'profile',schedule:'profile'};
    return parents[this.key]??this.key;
  })();
}
export { FrameGallery } from './frame-gallery';
