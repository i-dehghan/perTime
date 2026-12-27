import test from 'node:test';
import assert from 'node:assert/strict';
import { dateInBounds,boundedPickerDate,isoDay,monthCells,parseDay,shiftMonth } from '../src/features/shared/domain/jalali-date.ts';
import { bookingCandidates,tehranClock,overlapsOwnBooking } from '../src/features/shared/domain/persian-time-model.ts';
test('booking minimum date is inclusive and never reverses across Persian New Year',()=>{
 const today='2026-03-19';
 assert.equal(dateInBounds('2026-03-18',today,'2100-12-31'),false);
 assert.equal(dateInBounds(today,today,'2100-12-31'),true);
 assert.equal(dateInBounds('2026-03-21',today,'2100-12-31'),true);
 assert.equal(dateInBounds('2026-03-21','',today),false);
 assert.equal(isoDay(boundedPickerDate('2026-03-02',today,today)),today);
 const next=monthCells(shiftMonth(parseDay(today),1)).filter(Boolean);
 assert.ok(next.every(d=>dateInBounds(isoDay(d),today)));
 assert.equal(tehranClock(new Date('2026-03-19T21:00:00Z')).date,'2026-03-20');
});
test('service duration is independent from start step and never crosses a shift',()=>{
 const windows=[{start:'09:00',end:'11:00'},{start:'14:00',end:'15:00'}];
 assert.deepEqual(bookingCandidates(windows,30,45),[
  {start:'09:00',end:'09:45'},{start:'09:30',end:'10:15'},{start:'10:00',end:'10:45'},{start:'14:00',end:'14:45'}]);
 assert.deepEqual(bookingCandidates(windows,60,30),[{start:'09:00',end:'09:30'},{start:'10:00',end:'10:30'},{start:'14:00',end:'14:30'}]);
 assert.deepEqual(bookingCandidates(windows,4,30),[]);
 assert.deepEqual(bookingCandidates(windows,30,241),[]);
});

test('own active bookings block overlapping candidates; exclude only the appointment being edited',()=>{
 const date='2026-12-29',slot={start:'15:00',end:'15:30'};
 const booking={id:19, date,status:'pending',start:'14:45',end:'15:15'};
 assert.equal(overlapsOwnBooking(date,slot,[booking]),true);
 assert.equal(overlapsOwnBooking(date,slot,[{...booking,status:'accepted'}]),true);
 assert.equal(overlapsOwnBooking(date,slot,[{...booking,status:'cancelled'}]),false);
 assert.equal(overlapsOwnBooking(date,slot,[{...booking,status:'rejected'}]),false);
 assert.equal(overlapsOwnBooking(date,slot,[{...booking,end:'15:00'}]),false);
 assert.equal(overlapsOwnBooking(date,slot,[{...booking,date:'2026-12-30'}]),false);
 assert.equal(overlapsOwnBooking(date,slot,[booking],19),false);
});
