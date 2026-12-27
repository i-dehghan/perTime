export interface PortalAccount {role:string;displayName?:string;maskedMobile?:string}
export interface PortalProfilePort {
 isWorkspace():Promise<boolean>;
 me(workspace:boolean):Promise<PortalAccount>;
 logout(workspace:boolean):Promise<void>;
}
export class PortalProfileQuery {
 private readonly port:PortalProfilePort;
 constructor(port:PortalProfilePort){this.port=port;}
 async read(){
   const workspace=await this.port.isWorkspace(),account=await this.port.me(workspace);return {workspace,account};
 }
}
