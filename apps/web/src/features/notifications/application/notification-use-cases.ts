import type { Notice,RecurringNoticePreference,ReminderPreference,PushConfiguration } from '../domain/notices';
export type NoticeRole='customer'|'provider';
export type NoticeCommand={kind:'simulate'}|{kind:'mark-read';id:Notice['id']}|{kind:'preferences';value:RecurringNoticePreference};
export interface BookingReference {local:boolean;businessId:number|string;bookingId:number|string}
export interface PushRegistration {endpoint:string;publicKey:string;authSecret:string}
export interface NotificationPort {
  isLocal():Promise<boolean>;
  unreadCount(role:NoticeRole):Promise<number>;
  read(local:boolean,role:NoticeRole):Promise<Notice[]>;
  readRecurringPreferences():Promise<RecurringNoticePreference>;
  execute(local:boolean,role:NoticeRole,command:NoticeCommand):Promise<void>;
  bookingReminder(booking:BookingReference):Promise<ReminderPreference>;
  saveBookingReminder(booking:BookingReference,value:ReminderPreference):Promise<void>;
  pushConfiguration():Promise<PushConfiguration>;
  registerDevice(registration:PushRegistration):Promise<void>;
  removeDevice(endpoint:string):Promise<void>;
}
export class InboxUseCases {
  private readonly port:NotificationPort;
  constructor(port:NotificationPort){this.port=port;}
  isLocal(){return this.port.isLocal();}
  read(local:boolean,role:NoticeRole){return this.port.read(local,role);}
  recurringPreferences(){return this.port.readRecurringPreferences();}
  async commit(local:boolean,role:NoticeRole,command:NoticeCommand){
    if(command.kind==='preferences'&&(!local||role!=='customer'||!Number.isInteger(command.value.days)||command.value.days<1||command.value.days>30))throw new RangeError('Invalid recurring preferences');
    if(command.kind==='simulate'&&!local)throw new Error('Local simulation only');
    await this.port.execute(local,role,command);
    return this.port.read(local,role);
  }
}
