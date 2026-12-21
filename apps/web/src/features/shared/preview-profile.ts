import { Component,inject,signal } from '@angular/core';
import { ActivatedRoute,Router,RouterLink } from '@angular/router';
import { IdentityApi } from '../access/identity-api';
import { WorkspaceApi } from '../live/workspace-api';
import { customer,provider } from '../design-preview/preview-screens';
@Component({selector:'pertime-preview-profile',imports:[RouterLink],templateUrl:'./preview-profile.html'})
export class PreviewProfile {
  private readonly route=inject(ActivatedRoute);private readonly api=inject(WorkspaceApi);private readonly router=inject(Router);
  private readonly identity=inject(IdentityApi);private workspace=false;
  readonly role=this.route.snapshot.data['role'] as 'customer'|'provider';
  readonly key=this.route.snapshot.data['screen'] as string;
  readonly screen=(this.role==='customer'?customer:provider)[this.key];
  readonly path='/'+this.role;readonly notice=signal('');
  readonly session=signal<'loading'|'ready'|'error'>('loading');
  constructor(){void this.api.status().then(status=>{this.workspace=status.workspace===true;return this.workspace?this.api.get<{role:string}>('/me'):this.identity.me();}).then(u=>this.session.set(u.role===this.role?'ready':'error')).catch(()=>this.session.set('error'));}
  async logout(){try{if(this.workspace)await this.api.post('/logout',{});else await this.identity.logout();await this.router.navigate(['/',this.role,'login']);}catch{this.notice.set('خروج ناموفق بود.');}}
}
