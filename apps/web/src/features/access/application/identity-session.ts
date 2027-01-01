import { isolatedOtpAutofill } from '../domain/otp-autofill';
export type AccountRole='customer'|'provider'|'admin';
export interface AccountIdentity { accountId:string; role:AccountRole; displayName?:string; maskedMobile?:string }
export interface OtpRequest { challengeId:string; resendSeconds:number; expiresSeconds:number; testCode?:unknown }
export interface AccessMode { testAuthentication:boolean; adminPasswordEnabled:boolean; independentSessions?:boolean; centralSso?:boolean }
export interface Challenge {mobile:string;role:AccountRole;challengeId:string;resendAt:number;displayName?:string;testAuthentication:boolean}
export interface IdentityPort {
 accessMode():Promise<AccessMode>;
 signInAdmin(username:string,password:string):Promise<AccountIdentity>;
 request(mobile:string,role:AccountRole):Promise<OtpRequest>;
 verify(input:{mobile:string;challengeId:string;code:string;role:AccountRole;displayName?:string},registration:boolean):Promise<AccountIdentity>;
 me(role?:AccountRole):Promise<AccountIdentity>;
 logout():Promise<void>;
}
export class IdentitySession{
 private readonly port:IdentityPort;
 private readonly clock:()=>number;
 private readonly clearSelection:()=>void;
 constructor(port:IdentityPort,clock:()=>number=Date.now,clearSelection:()=>void=()=>{}){this.port=port;this.clock=clock;this.clearSelection=clearSelection;}
 // Challenge/navigation state is deliberately memory-only.
 pending:Challenge|null=null;
 private pendingTestCode='';
 takeTestCode(role:AccountRole):string{
   if(this.pending?.role!==role||!this.pending.testAuthentication)return '';
   const code=this.pendingTestCode;this.pendingTestCode='';return code;
 }
 accessMode(){return this.port.accessMode();}
 async signInAdmin(username:string,password:string){
   const result=await this.port.signInAdmin(username,password);this.clear();return result;
 }
 async request(mobile:string,role:AccountRole,displayName?:string,testAuthentication=false){
   this.pendingTestCode='';
   const result=await this.port.request(mobile,role);
   this.pending={mobile,role,challengeId:result.challengeId,resendAt:this.clock()+result.resendSeconds*1000,displayName,testAuthentication};
   this.pendingTestCode=isolatedOtpAutofill(testAuthentication, result.testCode);
 }
 async verify(code:string,role:AccountRole){
   const pending=this.pending;if(!pending||pending.role!==role)throw new Error('No matching challenge.');
   const registration=role!=='admin'&&pending.displayName!==undefined;
   const result=await this.port.verify({mobile:pending.mobile,challengeId:pending.challengeId,code,role,displayName:pending.displayName},registration);
   this.clear();return result;
 }
 me(role?:AccountRole){return this.port.me(role);}
 async logout(){await this.port.logout();this.clear();this.clearSelection();}
 private clear(){this.pending=null;this.pendingTestCode='';}
}
