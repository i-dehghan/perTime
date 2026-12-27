import { OperationsApi } from '../../shared/infrastructure/operations-api';
import { Injectable,InjectionToken,inject } from '@angular/core';
import { HttpClient,HttpHeaders } from '@angular/common/http';
import { firstValueFrom,timeout } from 'rxjs';
import { IdentitySession,type IdentityPort,type AccountRole,type AccountIdentity,type AccessMode,type OtpRequest } from '../application/identity-session';
export type { AccountRole,AccountIdentity,AccessMode,OtpRequest } from '../application/identity-session';

@Injectable({providedIn:'root'})
class HttpIdentityPort implements IdentityPort {
 private readonly http=inject(HttpClient);
 private readonly base='/api/v1/identity';
 private readonly headers=new HttpHeaders({'X-PerTime-Identity':'1'});
 accessMode(){return firstValueFrom(this.http.get<AccessMode>(this.base+'/access-mode').pipe(timeout(8000)));}
 signInAdmin(username:string,password:string){return firstValueFrom(this.http.post<AccountIdentity>(this.base+'/admin/login',{username,password},{headers:this.headers}).pipe(timeout(15000)));}
 request(mobile:string,role:AccountRole){return firstValueFrom(this.http.post<OtpRequest>(this.base+'/otp/request',{mobile,role},{headers:this.headers}).pipe(timeout(25000)));}
 verify(input:{mobile:string;challengeId:string;code:string;role:AccountRole;displayName?:string},registration:boolean){return firstValueFrom(this.http.post<AccountIdentity>(this.base+(registration?'/'+input.role+'/register':'/otp/verify'),input,{headers:this.headers}).pipe(timeout(15000)));}
 me(role?:AccountRole){return firstValueFrom(this.http.get<AccountIdentity>(this.base+'/me',role?{headers:this.headers.set('X-PerTime-Panel',role)}:{}).pipe(timeout(8000)));}
 logout(){return firstValueFrom(this.http.post<void>(this.base+'/logout',{},{headers:this.headers}).pipe(timeout(8000)));}
}
// Angular composition only. The session state and OTP workflow are application-owned.
export const IDENTITY_SESSION=new InjectionToken<IdentitySession>('Identity session',{providedIn:'root',factory:()=>{
 const port=inject(HttpIdentityPort),operations=inject(OperationsApi);
 return new IdentitySession(port,Date.now,()=>operations.selectedBusinessId=null);
}});
