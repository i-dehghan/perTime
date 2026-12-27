import { Injectable,InjectionToken,inject } from '@angular/core';
import { IDENTITY_SESSION } from './http-identity';
import { WorkspaceApi } from '../../shared/infrastructure/workspace-api';
import type { PortalProfilePort,PortalAccount } from '../application/portal-profile';
@Injectable({providedIn:'root'})
class HttpPortalProfile implements PortalProfilePort{
 private readonly workspace=inject(WorkspaceApi);
 private readonly identity=inject(IDENTITY_SESSION);
 async isWorkspace(){return (await this.workspace.status()).workspace===true;}
 me(workspace:boolean){return workspace?this.workspace.get<PortalAccount>('/me'):this.identity.me();}
 async logout(workspace:boolean){if(workspace){await this.workspace.post('/logout',{});this.workspace.selectedBusinessId=null;}else await this.identity.logout();}
}
export const PORTAL_PROFILE=new InjectionToken<PortalProfilePort>('Portal profile',{providedIn:'root',factory:()=>inject(HttpPortalProfile)});
