import type { Business,CustomerBusinessDetails,CustomerData,History,Preferences,RowId } from '../domain/connected-customer';
import type { ExploreBusiness,ExploreCursor,ExplorePage } from '../domain/explore-model';
import { exploreCursor } from '../domain/explore-model';
import { isRecurrenceUpcoming } from '../../recurrence/domain/service-recurrence';

export interface RecurringDate {businessId:string;effectiveDue:string;effectiveDueAtUtc?:string|null}
export interface CustomerStatus {workspace?:boolean;ready?:boolean;localAcceptance?:boolean}
export interface CustomerPort {
  status():Promise<CustomerStatus>;
  connectedData(local:boolean):Promise<CustomerData>;
  details(local:boolean,id:string):Promise<CustomerBusinessDetails&{history?:History[]}>;
  explore(local:boolean,query:string,category:string,savedOnly:boolean,cursor:ExploreCursor|null):Promise<ExplorePage>;
  publicProfile(local:boolean,id:string):Promise<ExploreBusiness>;
  recurring():Promise<RecurringDate[]>;
  setReminder(local:boolean,businessId:RowId,enabled:boolean):Promise<void>;
  setSaved(businessId:RowId,saved:boolean):Promise<void>;
  setWeekdays(businessId:RowId,weekdays:number):Promise<void>;
  setDue(local:boolean,visit:History,overrideDate:string|null,reset:boolean):Promise<void>;
  setPreferences(businessId:RowId,preferences:Preferences):Promise<void>;
  photoUrl(local:boolean,id:RowId):string;
}
export class CustomerUseCases {
  private readonly port:CustomerPort;
  constructor(port:CustomerPort){this.port=port;}
  status(){return this.port.status();}
  publicProfile(local:boolean,id:string){return this.port.publicProfile(local,id);}
  async load(local:boolean,detailId:string|null){
    const data=await this.port.connectedData(local);
    if(!detailId||!data.businesses.some(b=>String(b.id)===detailId))return {data,details:null};
    const details=await this.port.details(local,detailId);
    return {data:{businesses:data.businesses,visits:details.history?.map(v=>{const current=data.visits.find(r=>r.id===v.id);return current?{...current,customFields:v.customFields}:v;})??data.visits},details};
  }
  async explore(local:boolean,query:string,category:string,savedOnly:boolean,cursor:ExploreCursor|null){
    const page=await this.port.explore(local,query,category,savedOnly,cursor);
    const next=exploreCursor(page);
    if(page.hasMore&&(!next||(cursor&&String(cursor.id)===String(next.id)&&cursor.isMember===next.isMember)))throw new Error('Invalid continuation');
    return {items:page.items,next,hasMore:page.hasMore,categories:page.categories};
  }
  async upcomingByBusiness(now:Date){
    const obligations=await this.port.recurring();
    const dates=new Map<string,{date:string;utc?:string|null}>();
    for(const r of obligations){
      if(!isRecurrenceUpcoming(r.effectiveDue,r.effectiveDueAtUtc,now))continue;
      const old=dates.get(r.businessId);
      if(!old||(r.effectiveDueAtUtc??r.effectiveDue)<(old.utc??old.date))dates.set(r.businessId,{date:r.effectiveDue,utc:r.effectiveDueAtUtc});
    }
    return dates;
  }
}
