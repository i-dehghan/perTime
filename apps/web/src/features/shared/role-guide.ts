import { Component, Input, OnInit, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { guideDismissKey, guideProgress, guideSteps, type GuideRole } from './role-guide-model';

// Role-only UI settings are harmless to retain across route navigation even
// when browser storage is blocked. They contain no account identifier.
const dismissed = new Set<GuideRole>();
const currentStep = new Map<GuideRole,number>();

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

  ngOnInit(){
    let seen=dismissed.has(this.role);
    try{seen=seen||localStorage.getItem(guideDismissKey(this.role))==='dismissed';}catch{/* storage can be disabled */}
    this.stepIndex.set(Math.min(currentStep.get(this.role)??0,this.steps().length-1));
    this.opened.set(!seen);
  }
  open(){
    // Re-opening starts the walkthrough again; it remains open on return
    // from linked screens until the visitor closes it explicitly.
    dismissed.delete(this.role);
    try{localStorage.removeItem(guideDismissKey(this.role));}catch{/* storage can be disabled */}
    this.move(0);
    this.opened.set(true);
  }
  move(index:number){
    const clamped=Math.min(Math.max(index,0),this.steps().length-1);
    this.stepIndex.set(clamped);
    currentStep.set(this.role,clamped);
  }
  dismiss(){
    dismissed.add(this.role);
    currentStep.delete(this.role);
    try{localStorage.setItem(guideDismissKey(this.role),'dismissed');}catch{/* no storage required */}
    this.opened.set(false);
  }
}
