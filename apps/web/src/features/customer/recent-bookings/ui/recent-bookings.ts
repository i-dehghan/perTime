import { Component, OnInit, DestroyRef, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BookingRealtime } from '../../../bookings/infrastructure/booking-realtime';
import { jalaliFormat,parseDay } from '../../../shared/domain/jalali-date';
import { persianTime } from '../../../shared/domain/persian-time-model';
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
  private readonly realtime=inject(BookingRealtime);
  private readonly destroy=inject(DestroyRef);
  readonly rows=signal<RecentBooking[]>([]);
  readonly period=signal<Pick<RecentBookingPage,'from'|'through'>|null>(null);
  readonly loading=signal(false);
  readonly error=signal(false);
  readonly hasMore=signal(false);
  readonly statusLabel=recentBookingStatus;
  readonly time=persianTime;
  private nextPage=1;
  private refreshPending=false;
  private destroyed=false;
  ngOnInit(){
    void this.reload();
    const unsubscribe=this.realtime.subscribe('customer',()=>void this.refreshRecent());
    this.destroy.onDestroy(()=>{this.destroyed=true;unsubscribe();});
  }
  private async refreshRecent(){
    if(this.destroyed)return;
    if(this.loading()){this.refreshPending=true;return;}
    this.nextPage=1;
    await this.load(true);
  }
  date(value:string){const day=parseDay(value);return day?jalaliFormat.format(day):'—';}
  async reload(){if(this.loading())return;this.rows.set([]);this.period.set(null);this.hasMore.set(false);this.nextPage=1;await this.load();}
  async load(replace=false){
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
      }else{if(replace)this.rows.set([]);this.append(data);}
    }catch{if(replace){this.rows.set([]);this.period.set(null);this.hasMore.set(false);}this.error.set(true);}
    finally{this.loading.set(false);if(this.refreshPending){this.refreshPending=false;queueMicrotask(()=>void this.refreshRecent());}}
  }
  private append(data:RecentBookingPage){
    this.period.set({from:data.from,through:data.through});
    this.rows.update(old=>{const seen=new Set(old.map(x=>x.id));return [...old,...data.items.filter(x=>!seen.has(x.id))];});
    this.hasMore.set(data.hasMore);this.nextPage++;
  }
}
