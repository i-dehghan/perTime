import { Injectable,InjectionToken,inject } from '@angular/core';
import { HttpClient,HttpHeaders } from '@angular/common/http';
import { firstValueFrom,timeout } from 'rxjs';
import { OperationsApi } from '../../shared/infrastructure/operations-api';
import { WorkspaceApi } from '../../shared/infrastructure/workspace-api';
import type { NotificationPort,BookingReference,NoticeCommand,NoticeRole,PushRegistration } from '../application/notification-use-cases';
import { normalizeNotice,type Notice,type RecurringNoticePreference,type ReminderPreference,type PushConfiguration } from '../domain/notices';
const key=(id:string|number)=>encodeURIComponent(String(id));
@Injectable({providedIn:'root'})
class HttpNotificationPort implements NotificationPort {
 private readonly http=inject(HttpClient);
 private readonly workspace=inject(WorkspaceApi);
 private readonly operations=inject(OperationsApi);
 async isLocal(){return (await this.workspace.status()).workspace===true;}
 async unreadCount(role:NoticeRole){
   const headers=new HttpHeaders({'X-PerTime-Panel':role});
   const status=await firstValueFrom(this.http.get<{workspace?:boolean}>('/api/v1/status',{headers}).pipe(timeout(8000)));
   const path=status.workspace?'/api/v1/workspace/notifications':'/api/v1/operations/'+role+'/notifications';
   const notices=await firstValueFrom(this.http.get<{isRead?:boolean;readUtc?:string|null}[]>(path,{headers}).pipe(timeout(8000)));
   return notices.filter(n=>status.workspace?n.isRead===false:n.readUtc===null).length;
 }
 async read(local:boolean,role:NoticeRole){
   return local?this.workspace.get<Notice[]>('/notifications'):(await this.operations.list<{id:string;kind:string;message:string;createdUtc:string;readUtc:string|null}>('/'+role+'/notifications')).map(normalizeNotice);
 }
 readRecurringPreferences(){return this.workspace.get<RecurringNoticePreference>('/customer/reminder-preferences');}
 async execute(local:boolean,role:NoticeRole,command:NoticeCommand){
   switch(command.kind){
     case 'simulate':await this.workspace.post('/notifications/simulate',{});break;
     case 'mark-read':await (local?this.workspace:this.operations).post((local?'':'/'+role)+'/notifications/'+key(command.id)+'/read',{});break;
     case 'preferences':await this.workspace.post('/customer/reminder-preferences',command.value);break;
   }
 }
 private reminderPath(booking:BookingReference){return booking.local?'/customer/bookings/'+key(booking.bookingId)+'/reminder':'/customer/businesses/'+key(booking.businessId)+'/bookings/'+key(booking.bookingId)+'/reminder';}
 bookingReminder(booking:BookingReference){return (booking.local?this.workspace:this.operations).get<ReminderPreference>(this.reminderPath(booking));}
 async saveBookingReminder(booking:BookingReference,value:ReminderPreference){await (booking.local?this.workspace:this.operations).post(this.reminderPath(booking),value);}
 pushConfiguration(){return this.operations.get<PushConfiguration>('/customer/push/configuration');}
 async registerDevice(registration:PushRegistration){await this.operations.post('/customer/push/subscribe',registration);}
 async removeDevice(endpoint:string){await this.operations.post('/customer/push/unsubscribe',{endpoint});}
}
export const NOTIFICATION_PORT=new InjectionToken<NotificationPort>('Notification capability',{providedIn:'root',factory:()=>inject(HttpNotificationPort)});
