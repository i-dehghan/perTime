import { Injectable,InjectionToken,inject } from '@angular/core';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import { OperationsApi,type OperationBusiness } from '../../shared/infrastructure/operations-api';
import { WorkspaceApi,type NamedRow,type ServiceRow,type FieldDefinition,type VisitRow,toServiceVisit } from '../../shared/infrastructure/workspace-api';
import type { Client } from '../domain/provider-client-model';
import { scopedCategories,type ProviderId,type ProviderCategory,type Named,type BusinessProfile,type BusinessProfileWrite,type WorkSchedule,type CatalogService,type CatalogField,type ServiceField,type ServiceWrite,type ServiceFieldWrite,type VisitWrite,type ClientWorkspace,type ProviderDashboard,type ProviderVisit,type DashboardVisit } from '../domain/provider-records';
import type { ProviderPort } from '../application/provider-use-cases';
interface ProviderDue {visitId:string;relationshipId:string;serviceId:string;serviceName:string;visitedOn:string;effectiveDue:string;effectiveDueAtUtc?:string|null}
const key=(id:ProviderId)=>encodeURIComponent(String(id));
@Injectable({providedIn:'root'})
class HttpProviderPort implements ProviderPort {
  private readonly workspace=inject(WorkspaceApi);
  private readonly operations=inject(OperationsApi);
  private readonly identity=inject(IDENTITY_SESSION);
  private transport(local:boolean){return local?this.workspace:this.operations;}
  private base(local:boolean,id:ProviderId){return (local?'':'/provider')+'/businesses/'+key(id);}
  status(){return this.workspace.status();}
  async requireProvider(){if((await this.identity.me()).role!=='provider')throw new Error('Wrong role');}
  rememberedBusiness(local:boolean){return local?this.workspace.selectedBusinessId:this.operations.selectedBusinessId;}
  rememberBusiness(id:ProviderId){if(typeof id==='number')this.workspace.selectedBusinessId=id;else this.operations.selectedBusinessId=id;}
  businesses(local:boolean){return local?this.workspace.get<NamedRow[]>('/businesses'):this.operations.list<OperationBusiness>('/provider/businesses');}
  categories(local:boolean){return local?this.workspace.get<NamedRow[]>('/categories'):this.operations.get<ProviderCategory[]>('/provider/categories');}
  async dashboard(local:boolean,id:ProviderId):Promise<ProviderDashboard>{
    const base=this.base(local,id);
    if(local){
      const [clients,visits,bookings]=await Promise.all([this.workspace.get<Client[]>(base+'/customer-records'),this.workspace.get<VisitRow[]>(base+'/customer-visits'),this.workspace.get<{status:string}[]>(base+'/bookings')]);
      return {clients,visits:visits.map(toServiceVisit),due:[],pendingBookings:bookings.filter(b=>b.status==='pending').length};
    }
    const [clients,visits,bookings,due]=await Promise.all([this.operations.list<{id:string;displayName:string;mobile:string}>(base+'/customers'),this.operations.list<DashboardVisit>(base+'/customer-visits'),this.operations.list<{status:string}>(base+'/bookings'),this.operations.list<ProviderDue>(base+'/recurring')]);
    return {clients:clients.map(c=>({id:c.id,name:c.displayName,mobile:c.mobile,confirmed:true})),visits,due:due.map(v=>({id:v.visitId,clientId:v.relationshipId,service:v.serviceName,date:v.visitedOn,nextDate:v.effectiveDue,providerDueAtUtc:v.effectiveDueAtUtc,categoryId:'',serviceId:v.serviceId,customFields:[],note:''})),pendingBookings:bookings.filter(b=>b.status==='pending').length};
  }
  async clients(local:boolean,id:ProviderId,localAcceptance:boolean):Promise<ClientWorkspace>{
    const base=this.base(local,id);
    if(local){
      const [clients,visits,services,categories,fields,serviceFields]=await Promise.all([this.workspace.get<Client[]>(base+'/customer-records'),this.workspace.get<VisitRow[]>(base+'/customer-visits'),this.workspace.get<ServiceRow[]>(base+'/services'),this.workspace.get<NamedRow[]>('/categories'),this.workspace.get<FieldDefinition[]>('/fields'),this.workspace.get<CatalogField[]>(base+'/service-visit-fields')]);
      return {clients:clients.map(c=>({...c,confirmed:localAcceptance})),visits:visits.map(toServiceVisit),fields:[...fields.filter(f=>services.some(s=>s.categoryId===f.categoryId)),...serviceFields],services,categories:scopedCategories(categories,services,visits)};
    }
    const [clients,visits,services,categories,serviceFields]=await Promise.all([this.operations.list<{id:string;displayName:string;mobile:string}>(base+'/customers'),this.operations.list<ProviderVisit>(base+'/customer-visits'),this.operations.get<CatalogService[]>(base+'/services'),this.operations.get<Named[]>('/provider/categories'),this.operations.get<CatalogField[]>(base+'/service-visit-fields')]);
    const fields=await Promise.all([...new Set(services.map(s=>s.categoryId))].map(category=>this.inheritedFields(false,category)));
    return {clients:clients.map(c=>({id:c.id,name:c.displayName,mobile:c.mobile,confirmed:true})),visits,fields:[...fields.flat(),...serviceFields],services,categories:scopedCategories(categories,services,visits)};
  }
  async createLocalClient(id:ProviderId,name:string,mobile:string){return await this.workspace.post(this.base(true,id)+'/customer-records',{name,mobile}) as {id:number};}
  async saveVisit(local:boolean,id:ProviderId,visit:VisitWrite){await this.transport(local).post(this.base(local,id)+'/customer-visits',visit);}
  profile(local:boolean,id:ProviderId){return this.transport(local).get<BusinessProfile|null>(this.base(local,id)+'/profile');}
  async saveProfile(local:boolean,profile:BusinessProfileWrite):Promise<{id:ProviderId}>{return local?await this.workspace.post('/businesses/profile',profile) as {id:number}:this.operations.post<{id:string}>('/provider/businesses/profile',profile);}
  schedule(local:boolean,id:ProviderId){return this.transport(local).get<WorkSchedule>(this.base(local,id)+'/work-schedule');}
  async saveSchedule(local:boolean,id:ProviderId,schedule:WorkSchedule){await this.transport(local).post(this.base(local,id)+'/work-schedule',schedule);}
  photoUrl(local:boolean,id:ProviderId,version:number){return this.transport(local).businessPhotoUrl('provider',String(id),version);}
  removePhoto(local:boolean,id:ProviderId){return this.transport(local).removeBusinessPhoto(String(id));}
  async uploadPhoto(local:boolean,id:ProviderId,photo:{bytes:ArrayBuffer;mediaType:string}){await this.transport(local).uploadBusinessPhoto(String(id),new File([photo.bytes],'business-photo',{type:photo.mediaType}));}
  serviceCatalog(local:boolean,id:ProviderId){return this.transport(local).get<CatalogService[]>(this.base(local,id)+'/service-catalog');}
  async setCategory(local:boolean,id:ProviderId,categoryId:ProviderId){await this.transport(local).post(this.base(local,id)+'/category',{categoryId});}
  async saveService(local:boolean,id:ProviderId,editing:ProviderId|null,service:ServiceWrite){await this.transport(local).post(this.base(local,id)+'/services'+(editing===null?'':'/'+key(editing)),service);}
  async setServiceActive(local:boolean,id:ProviderId,serviceId:ProviderId,isActive:boolean){await this.transport(local).post(this.base(local,id)+'/services/'+key(serviceId)+'/active',{isActive});}
  private fieldsPath(local:boolean,id:ProviderId,serviceId:ProviderId){return this.base(local,id)+'/services/'+key(serviceId)+'/fields';}
  serviceFields(local:boolean,id:ProviderId,serviceId:ProviderId){return this.transport(local).get<ServiceField[]>(this.fieldsPath(local,id,serviceId));}
  inheritedFields(local:boolean,categoryId:ProviderId){return local?this.workspace.get<FieldDefinition[]>('/fields'):this.operations.get<CatalogField[]>('/provider/categories/'+key(categoryId)+'/fields');}
  async addServiceField(local:boolean,id:ProviderId,serviceId:ProviderId,field:ServiceFieldWrite){await this.transport(local).post(this.fieldsPath(local,id,serviceId),field);}
  async setFieldActive(local:boolean,id:ProviderId,serviceId:ProviderId,fieldId:ProviderId,isActive:boolean){await this.transport(local).post(this.fieldsPath(local,id,serviceId)+'/'+key(fieldId)+'/active',{isActive});}
}
export const PROVIDER_PORT=new InjectionToken<ProviderPort>('Provider capability',{providedIn:'root',factory:()=>inject(HttpProviderPort)});
