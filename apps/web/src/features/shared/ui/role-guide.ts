import { Component, Input, OnInit, computed, signal, inject, DestroyRef } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IDENTITY_SESSION } from '../../access/infrastructure/http-identity';
import { guideAccountKey, guideDismissKey, guideProgress, guideSteps, type GuideRole } from '../role-guide-model';

// Memory fallback when browser storage is disabled. Neither state path stores
// session tokens, phone numbers, names or raw account IDs.
const seenInMemory = new Set<string>();

@Component({
  selector:'pertime-role-guide',
  imports:[RouterLink],
  templateUrl:'./role-guide.html',
  styleUrl:'./role-guide.scss'
})
export class RoleGuide implements OnInit {
  @Input({required:true}) role:GuideRole='customer';
  readonly opened=signal(false);
  readonly stepIndex=signal(0);
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly steps=()=>guideSteps(this.role);
  readonly step=computed(()=>this.steps()[this.stepIndex()]);
  readonly progress=computed(()=>guideProgress(this.stepIndex(),this.steps().length));

  private readonly identity=inject(IDENTITY_SESSION);
  private readonly destroyRef=inject(DestroyRef);
  private preferenceKey:string|null=null;
  readonly loaded=signal(false);

  async ngOnInit(){
    try{
      const account=await this.identity.me(this.role);
      if(this.destroyRef.destroyed||account.role!==this.role||!account.accountId)return;
      const key=await guideAccountKey(this.role,account.accountId);
      if(this.destroyRef.destroyed)return;
      this.preferenceKey=key;
      let seen=seenInMemory.has(key);
      try{
        seen=seen||localStorage.getItem(key)==='seen';
        // Migrate the old role-only dismissal once, rather than automatically
        // re-showing the guide to someone who previously dismissed it.
        const legacy=guideDismissKey(this.role);
        if(localStorage.getItem(legacy)==='dismissed'){
          seen=true;
          localStorage.setItem(key,'seen');
          localStorage.removeItem(legacy);
        }
      }catch{/* browser preference storage can be blocked */}
      this.stepIndex.set(0);
      if(!seen){
        // Record the first automatic presentation, not just dismissal.
        // Navigation, reload and repeat sign-in no longer reopen it.
        this.markSeen();
        this.opened.set(true);
      }
    }catch{/* Authentication/storage lookup failure leaves manual help available. */}
    finally{if(!this.destroyRef.destroyed)this.loaded.set(true);}
  }
  private markSeen(){
    const key=this.preferenceKey;
    if(!key)return;
    seenInMemory.add(key);
    try{localStorage.setItem(key,'seen');}catch{/* memory fallback */}
  }
  open(){
    this.markSeen();this.move(0);this.opened.set(true);
  }
  move(index:number){
    this.stepIndex.set(Math.min(Math.max(index,0),this.steps().length-1));
  }
  dismiss(){
    this.markSeen();this.opened.set(false);
  }
}
