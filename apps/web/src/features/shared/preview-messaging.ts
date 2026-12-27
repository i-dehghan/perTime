import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { customer, provider } from '../design-preview/preview-screens';
import { providerClients, chatThreads, customerUnreadContacts } from '../design-preview/preview-state';
import { toSignal } from '@angular/core/rxjs-interop';
import { availableBusinesses } from '../customer/ui/business-directory-state';
const demoNames = ['مخاطب نمونه ۱','مخاطب نمونه ۲','مخاطب نمونه ۳','مخاطب نمونه ۴'];

@Component({selector:'pertime-preview-messaging',imports:[RouterLink,ReactiveFormsModule],templateUrl:'./preview-messaging.html'})
export class PreviewMessaging {
  private readonly route=inject(ActivatedRoute);
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly config=this.role==='customer'?customer:provider;
  readonly screen=this.config[this.key];
  readonly path='/'+this.role;
  readonly query=signal('');
  readonly unread=customerUnreadContacts;
  constructor(){effect(()=>{if(this.role==='customer'&&this.key==='chat'){const name=this.contact();untracked(()=>this.unread.update(items=>items.filter(item=>item!==name)));}});}
  readonly filtered=computed(()=>{const names=this.role==='customer'?[...new Set([...demoNames,...availableBusinesses().map(b=>b.name),...Object.keys(chatThreads()).filter(k=>k.startsWith('customer:')).map(k=>k.slice('customer:'.length))])]:demoNames;return names.filter(n=>n.includes(this.query().trim()));});
  readonly draft=new FormControl('',{nonNullable:true});
  readonly contact=computed(()=>this.routeParams().get('contact') || 'مخاطب نمونه ۱');
  readonly routeParams=toSignal(this.route.queryParamMap,{initialValue:this.route.snapshot.queryParamMap});
  readonly messages=computed(()=>chatThreads()[this.role+':'+this.contact()]??[]);
  readonly requestTab=signal('active');
  readonly requestTabs=[{key:'active',label:'فعال'},{key:'accepted',label:'تأیید شده'},{key:'closed',label:'بسته شده'}];
  readonly sampleRequests=[{id:1,name:'کسب‌وکار نمونه ۱',state:'active'},{id:2,name:'کسب‌وکار نمونه ۲',state:'accepted'},{id:3,name:'کسب‌وکار نمونه ۳',state:'closed'}];
  readonly visibleRequests=computed(()=>this.sampleRequests.filter(item=>item.state===this.requestTab()));
  readonly clients=providerClients;
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{dateStyle:'long'}).format(new Date());
  send(){const value=this.draft.value.trim();if(value){const key=this.role+':'+this.contact();chatThreads.update(items=>({...items,[key]:[...(items[key]??[]),value]}));this.draft.reset();}}
}
