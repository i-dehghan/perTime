import { Component, input, output } from '@angular/core';

@Component({
  selector:'pertime-weekly-due-ring',
  template:`
    <div class="week-ring" [class.provider]="audience()==='provider'">
      <img class="ring-art" [src]="'assets/figma/'+audience()+'-week-ring.svg'" alt="" width="334" height="331">
      @for(point of markers;track point[0]){<img class="marker" src="assets/figma/weekday-marker.svg" alt="" width="8" height="8" [style.left.%]="point[0]" [style.top.%]="point[1]">}
      <div class="ring-content">
        <strong>موعد مراجعه‌های این هفته</strong>
        <span>{{date}}</span>
        <small>{{number.format(total())}} موعد فعال</small>
        <button type="button" [attr.aria-pressed]="todayOnly()" (click)="toggleToday.emit()">{{todayOnly()?'مشاهده همه موعدها':'مشاهده موعد امروز'}}</button>
      </div>
      <span class="badge">{{badge()}}</span>
    </div>`,
  styles:[`
    :host{display:block;padding-block:12px 20px}
    .week-ring{position:relative;max-inline-size:334px;aspect-ratio:334/331;margin:auto;display:grid;place-items:center;color:#3d3c41}
    .ring-art{position:absolute;inset:0;max-inline-size:100%;height:auto;transform:rotate(180deg);pointer-events:none}
    .marker{position:absolute;transform:translate(-50%,-50%);pointer-events:none}
    .ring-content{display:grid;justify-items:center;text-align:center;gap:8px;z-index:1;max-inline-size:65%;font-size:14px;line-height:1.5}
    small{color:#62656b;font-size:12px}
    button{min-block-size:44px;background:white;border:1px solid #d4d4d5;border-radius:16px;padding:4px 12px;color:#27262c;font:inherit;font-weight:600;cursor:pointer}
    .badge{position:absolute;inset-block-end:0;left:50%;transform:translate(-50%,20%);display:grid;place-items:center;padding:1px;border:5px solid #12b2b3;background:white;border-radius:50%;inline-size:60px;block-size:60px;box-sizing:border-box;font-size:11px;text-align:center;white-space:nowrap}
    .provider .badge{border-color:#ff6b5a}
    @media(max-width:360px){.ring-content{font-size:12px;gap:4px}button{padding:4px 8px}.badge{inline-size:54px;block-size:54px}}
  `]
})
export class WeeklyDueRing {
  readonly audience=input.required<'customer'|'provider'>();
  readonly total=input.required<number>();
  readonly badge=input.required<string>();
  readonly todayOnly=input(false);
  readonly toggleToday=output<void>();
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly date=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{weekday:'long',day:'numeric',month:'long',timeZone:'Asia/Tehran'}).format(new Date());
  readonly markers=[[17,18],[82,18],[5,50],[94,50],[17,79],[82,79],[50,94]];
}
