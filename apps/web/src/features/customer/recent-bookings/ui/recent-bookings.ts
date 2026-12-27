import { Component, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { jalaliFormat,parseDay } from '../../../design-preview/jalali-date';
import { persianTime } from '../../../shared/persian-time-model';
import { RecentBookingQuery } from '../application/recent-booking-query';
import { HttpRecentBookingStore } from '../infrastructure/http-recent-booking-store';
import { recentBookingStatus, type RecentBooking, type RecentBookingPage } from '../domain/recent-booking';

@Component({
  selector:'pertime-recent-bookings',
  imports:[RouterLink],
  templateUrl:'./recent-bookings.html',
  styleUrl:'./recent-bookings.scss'
})
export class RecentBookings implements OnInit {
  readonly local=input.required<boolean>();
  private readonly query=new RecentBookingQuery(inject(HttpRecentBookingStore));
  readonly rows=signal<RecentBooking[]>([]);
  readonly period=signal<Pick<RecentBookingPage,'from'|'through'>|null>(null);
  readonly loading=signal(false);
  readonly error=signal(false);
  readonly hasMore=signal(false);
  readonly statusLabel=recentBookingStatus;
  readonly time=persianTime;
  private nextPage=1;
  ngOnInit(){void this.reload();}
  date(value:string){const day=parseDay(value);return day?jalaliFormat.format(day):'—';}
  async reload(){if(this.loading())return;this.rows.set([]);this.period.set(null);this.hasMore.set(false);this.nextPage=1;await this.load();}
  async load(){
    if(this.loading())return;
    this.loading.set(true);this.error.set(false);
    try{
      const data=await this.query.execute(this.local(),this.nextPage);
      const old=this.period();
      // The server owns the Tehran date window. If midnight passed, restart
      // rather than mix pages from two different seven-day windows.
      if(old&&(old.from!==data.from||old.through!==data.through)){
        this.rows.set([]);this.period.set(null);this.nextPage=1;
        const fresh=await this.query.execute(this.local());
        this.append(fresh);
      }else this.append(data);
    }catch{this.error.set(true);}
    finally{this.loading.set(false);}
  }
  private append(data:RecentBookingPage){
    this.period.set({from:data.from,through:data.through});
    this.rows.update(old=>{const seen=new Set(old.map(x=>x.id));return [...old,...data.items.filter(x=>!seen.has(x.id))];});
    this.hasMore.set(data.hasMore);this.nextPage++;
  }
}
