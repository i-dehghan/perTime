import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { recentBookingStatus } from '../src/features/customer/recent-bookings/domain/recent-booking.ts';
import { RecentBookingQuery } from '../src/features/customer/recent-bookings/application/recent-booking-query.ts';

test('recent booking display distinguishes real booking statuses',()=>{
  assert.equal(recentBookingStatus('accepted'),'تأیید شده');
  assert.equal(recentBookingStatus('cancelled'),'لغو شده');
  assert.equal(recentBookingStatus('pending'),'در انتظار تأیید');
  assert.equal(recentBookingStatus('rejected'),'رد شده');
  assert.equal(recentBookingStatus('unknown'),'وضعیت نامشخص');
});
test('recent booking application uses the read port and bounded pages, without calculating client dates',async()=>{
  const result={from:'2026-12-21',through:'2026-12-27',items:[],hasMore:false};
  const calls=[];
  const query=new RecentBookingQuery({read:async(local,page)=>{calls.push([local,page]);return result;}});
  assert.equal(await query.execute(true,2),result);
  assert.deepEqual(calls,[[true,2]]);
  for(const page of [0,-1,1.5,10001])assert.throws(()=>query.execute(false,page),RangeError);
});
test('recent bookings domain/application remain independent of Angular/HTTP/DOM',()=>{
  const root=new URL('../src/features/customer/recent-bookings/',import.meta.url);
  for(const file of ['domain/recent-booking.ts','application/recent-booking-query.ts']){
    const source=readFileSync(new URL(file,root),'utf8');
    assert.doesNotMatch(source,/@angular|\/infrastructure\/|\/ui\/|\bfetch\(|\blocalStorage\b|\bdocument\b/);
  }
  const moduleProjects = [['Identity','PerTime.Identity','../PerTime.Identity.Domain/PerTime.Identity.Domain.csproj'],['Operations/Bookings','PerTime.Operations.Bookings.Application','../PerTime.Operations.Bookings.Domain/PerTime.Operations.Bookings.Domain.csproj']];
  for (const [module,name,reference] of moduleProjects) {
    const base = `../../backend/src/Modules/${module}/`;
    const application = readFileSync(new URL(`${base}${name}/${name}.csproj`,import.meta.url),'utf8');
    assert.doesNotMatch(application,/EntityFramework|Npgsql|AspNetCore|FrameworkReference|PackageReference/);
    assert.deepEqual([...application.matchAll(/<ProjectReference Include="([^"]+)"/g)].map(m=>m[1]),[reference]);
    const domain = readFileSync(new URL(`${base}${reference.slice(3)}`,import.meta.url),'utf8');
    assert.doesNotMatch(domain,/EntityFramework|Npgsql|AspNetCore|FrameworkReference|PackageReference/);
    assert.deepEqual([...domain.matchAll(/<ProjectReference Include="([^"]+)"/g)].map(m=>m[1]),module==='Identity'?[]:['../../SharedKernel/PerTime.Operations.SharedKernel/PerTime.Operations.SharedKernel.csproj']);
  }
});
