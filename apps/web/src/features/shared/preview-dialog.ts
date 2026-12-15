import { AfterViewInit, OnDestroy, Component, ElementRef, EventEmitter, Input, Output, ViewChild } from '@angular/core';

@Component({
  selector: 'pertime-preview-dialog',
  template: `<dialog #panel dir="rtl" [class.sheet]="sheet" [attr.aria-label]="heading" (cancel)="cancel($event)">
    <header><h2>{{heading}}</h2><button class="close" type="button" aria-label="بستن" (click)="dismissed.emit()">×</button></header>
    <div class="content"><ng-content/></div>
  </dialog>`,
  styles: [`:host{display:contents}dialog{box-sizing:border-box;inline-size:min(calc(100% - 24px),520px);max-block-size:calc(100dvh - 24px);padding:16px;border:0;border-radius:20px;color:#1c263e;background:white;overflow:auto}dialog::backdrop{background:#1c263e99}header{display:flex;align-items:center;justify-content:space-between;gap:12px;border-block-end:1px solid #e6e9e9;padding-block-end:8px}h2{font-size:17px;margin:0}.close{font:inherit;font-size:26px;min-inline-size:44px;min-block-size:44px;border:0;border-radius:10px;background:#f4f6f7;color:#1c263e;cursor:pointer}.close:focus-visible{outline:2px solid #008b89;outline-offset:2px}.content{min-inline-size:0;overflow-wrap:anywhere;padding-block-start:12px}@media(max-width:600px){dialog.sheet{inset-block-start:auto;inset-block-end:0;margin:0 auto;inline-size:100%;max-inline-size:100%;max-block-size:85dvh;border-radius:24px 24px 0 0;padding-block-end:max(16px,env(safe-area-inset-bottom))}}`]
})
export class PreviewDialog implements AfterViewInit, OnDestroy {
  @Input({required:true}) heading='';
  @Input() sheet=false;
  @Output() dismissed=new EventEmitter<void>();
  @ViewChild('panel',{static:true}) private panel!:ElementRef<HTMLDialogElement>;
  private opener:HTMLElement|null=null;
  ngAfterViewInit(){this.opener=document.activeElement instanceof HTMLElement?document.activeElement:null;const panel=this.panel.nativeElement;if(!panel.open)panel.showModal();}
  ngOnDestroy(){const panel=this.panel.nativeElement;if(panel.open)panel.close();if(this.opener?.isConnected)this.opener.focus();}
  cancel(event:Event){event.preventDefault();this.dismissed.emit();}
}
