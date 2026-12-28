import { selectProviderBusiness, type ProviderId,type Named,type ProviderCategory,type BusinessProfile,type BusinessProfileWrite,type WorkSchedule,type CatalogService,type CatalogField,type ServiceField,type ServiceWrite,type ServiceFieldWrite,type VisitWrite,type ClientWorkspace,type ProviderDashboard } from '../domain/provider-records';
export interface ProviderPort {
  status():Promise<{workspace?:boolean;ready?:boolean;localAcceptance?:boolean}>;
  requireProvider():Promise<void>;
  rememberedBusiness(local:boolean):ProviderId|null;
  rememberBusiness(id:ProviderId):void;
  businesses(local:boolean):Promise<Named[]>;
  categories(local:boolean):Promise<ProviderCategory[]>;
  dashboard(local:boolean,id:ProviderId):Promise<ProviderDashboard>;
  clients(local:boolean,id:ProviderId,localAcceptance:boolean):Promise<ClientWorkspace>;
  createLocalClient(id:ProviderId,name:string,mobile:string):Promise<{id:number}>;
  saveVisit(local:boolean,id:ProviderId,visit:VisitWrite):Promise<void>;
  profile(local:boolean,id:ProviderId):Promise<BusinessProfile|null>;
  saveProfile(local:boolean,profile:BusinessProfileWrite):Promise<{id:ProviderId}>;
  schedule(local:boolean,id:ProviderId):Promise<WorkSchedule>;
  saveSchedule(local:boolean,id:ProviderId,schedule:WorkSchedule):Promise<void>;
  photoUrl(local:boolean,id:ProviderId,version:number):string;
  removePhoto(local:boolean,id:ProviderId):Promise<void>;
  uploadPhoto(local:boolean,id:ProviderId,photo:{bytes:ArrayBuffer;mediaType:string}):Promise<void>;
  serviceCatalog(local:boolean,id:ProviderId):Promise<CatalogService[]>;
  setCategory(local:boolean,id:ProviderId,categoryId:ProviderId):Promise<void>;
  saveService(local:boolean,id:ProviderId,editing:ProviderId|null,service:ServiceWrite):Promise<void>;
  setServiceActive(local:boolean,id:ProviderId,serviceId:ProviderId,isActive:boolean):Promise<void>;
  serviceFields(local:boolean,id:ProviderId,serviceId:ProviderId):Promise<ServiceField[]>;
  inheritedFields(local:boolean,categoryId:ProviderId):Promise<CatalogField[]>;
  addServiceField(local:boolean,id:ProviderId,serviceId:ProviderId,field:ServiceFieldWrite):Promise<void>;
  setFieldActive(local:boolean,id:ProviderId,serviceId:ProviderId,fieldId:ProviderId,isActive:boolean):Promise<void>;
}
export class ProviderUseCases{
  private readonly port:ProviderPort;
  constructor(port:ProviderPort){this.port=port;}
  async open(query:string|null,current:ProviderId|null=null,validateRole=false,setup=false){
    const status=await this.port.status(),local=status.workspace===true;
    if(!local&&validateRole)await this.port.requireProvider();
    const businesses=await this.port.businesses(local);
    const requested=current??(local?(setup&&query?Number(query):Number(query)||this.port.rememberedBusiness(local)):(setup?query??this.port.rememberedBusiness(local):query||this.port.rememberedBusiness(local)));
    return {local,localAcceptance:status.localAcceptance===true,businesses,selected:selectProviderBusiness(businesses,requested)};
  }
  async setup(query:string|null){
    const view=await this.open(query,null,false,true);
    return {...view,categories:await this.port.categories(view.local)};
  }
  async fields(local:boolean,id:ProviderId,service:CatalogService){
    const [own,all]=await Promise.all([this.port.serviceFields(local,id,service.id),this.port.inheritedFields(local,service.categoryId)]);
    return {own,inherited:all.filter(f=>String(f.categoryId)===String(service.categoryId))};
  }
}
