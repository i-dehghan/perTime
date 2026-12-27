import { CustomerConnected, CustomerConnection } from './customer-connected';
import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PreviewNav } from '../../shared/ui/preview-nav';
import { MobilePageHeader } from '../../shared/ui/mobile-page-header';
import { PreviewDialog } from '../../shared/preview-dialog';
import { previewVisits, customerUnreadContacts } from '../../design-preview/preview-state';
import { jalaliFormat } from '../../shared/domain/jalali-date';
import { availableBusinesses } from './business-directory-state';
import { filterVisits, isInCurrentWeek, demoBusinesses, type DateFilter, type StatusFilter, type CustomerVisit } from '../domain/business-directory-model';

@Component({selector:'pertime-customer-home',imports:[CustomerConnected,RouterLink,PreviewNav,PreviewDialog,MobilePageHeader],templateUrl:'./customer-home.html',styleUrl:'./customer-home.scss'})
export class CustomerHome {
  readonly connection=new CustomerConnection();
  protected readonly query=signal('');
  protected readonly dateFilter=signal<DateFilter>('all');
  protected readonly statusFilter=signal<StatusFilter>('all');
  protected readonly filterOpen=signal(false);
  protected readonly actionVisitId=signal<number|null>(null);
  protected readonly unread=customerUnreadContacts;
  protected readonly now=new Date();
  protected readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{weekday:'long',day:'numeric',month:'long'}).format(this.now);
  protected readonly formatDate=(date:Date)=>jalaliFormat.format(date);
  protected readonly number=new Intl.NumberFormat('fa-IR');
  protected readonly weeklyAppointments=computed(()=>previewVisits().filter(v=>v.status==='active'&&isInCurrentWeek(v.date,this.now)));
  protected readonly services=computed(()=>[...new Set(this.weeklyAppointments().map(v=>v.serviceName))]);
  protected readonly visibleAppointments=computed(()=>filterVisits(previewVisits(),availableBusinesses(),this.query(),this.dateFilter(),this.statusFilter(),this.now));
  protected readonly selectedVisit=computed(()=>previewVisits().find(v=>v.id===this.actionVisitId()));
  protected businessName(item:CustomerVisit){return demoBusinesses.find(b=>b.id===item.businessId)?.name??'کسب‌وکار نمونه';}
  protected categoryName(item:CustomerVisit){return availableBusinesses().find(b=>b.id===item.businessId)?.categoryName??'کسب‌وکار غیرفعال';}
  protected cover(item:CustomerVisit){return demoBusinesses.find(b=>b.id===item.businessId)?.cover??null;}
  protected businessAvailable(item:CustomerVisit){return availableBusinesses().some(b=>b.id===item.businessId);}
  protected search(event:Event){this.query.set((event.target as HTMLInputElement).value);}
  protected toggleToday(){this.dateFilter.set(this.dateFilter()==='today'?'all':'today');}
  protected resetFilters(){this.query.set('');this.dateFilter.set('all');this.statusFilter.set('all');}
}
