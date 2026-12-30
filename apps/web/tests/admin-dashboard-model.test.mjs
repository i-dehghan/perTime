import test from 'node:test';
import assert from 'node:assert/strict';
import { activityPlot, statusPlot } from '../src/features/admin/application/admin-dashboard-model.ts';
import { adminPages, filterAdminNavigation } from '../src/features/admin/application/admin-navigation-model.ts';

test('admin activity plot uses actual weekly points, zero baseline and integer count ticks', () => {
  const plot = activityPlot([
    {date:'2026-12-20',visits:2,bookings:0},
    {date:'2026-12-21',visits:11,bookings:6},
    {date:'2026-12-22',visits:0,bookings:3},
  ]);
  assert.equal(plot.weeklyVisits, 13);
  assert.equal(plot.weeklyBookings, 9);
  assert.deepEqual(plot.grid.map(tick => tick.value), [0,3,6,9,12]);
  assert.deepEqual(plot.visits.map(point => point.x), [44,332,620]);
  assert.equal(plot.visits[2].y, plot.grid[0].y);
  assert.equal(plot.bookings[0].y, plot.grid[0].y);
  assert.ok(plot.visits[1].y >= plot.grid.at(-1).y);
  assert.ok(!plot.visitsLine.includes('NaN'));
});

test('one activity point is centered and an empty response never creates a made-up trend', () => {
  const one=activityPlot([{date:'2026-12-20',visits:0,bookings:0}]);
  assert.equal(one.visits[0].x,332);
  assert.equal(one.visits[0].y,184);
  const none=activityPlot([]);
  assert.equal(none.visitsLine,'');
  assert.equal(none.bookingsLine,'');
  assert.equal(none.visitsArea,'');
  assert.equal(none.weeklyVisits,0);
  assert.equal(none.weeklyBookings,0);
});

test('status chart depicts actual state percentage with neutral remainder and no fictional segment', () => {
  const plot=statusPlot([{label:'accepted',total:3},{label:'pending',total:1}],8);
  assert.deepEqual(plot.segments.map(segment=>segment.percent),[38,13]);
  assert.match(plot.background,/#5bd7af 0deg 135deg/);
  assert.match(plot.background,/#f5bc68 135deg 180deg/);
  assert.match(plot.background,/#263651 180deg 360deg/);
  assert.equal(statusPlot([],0).background,'conic-gradient(#263651 0deg 360deg)');
});

test('grouped admin navigation retains every route exactly once and search filters without empty groups', () => {
  assert.deepEqual(adminPages.map(p=>p.key),['dashboard','users','businesses','categories','services','fields','visits','bookings','notifications','settings','subscriptions','wallets','financial-report','support']);
  assert.deepEqual(filterAdminNavigation('اعلان').map(g=>g.pages.map(p=>p.key)),[['notifications']]);
  assert.deepEqual(filterAdminNavigation('  مالی  ').map(g=>g.pages.map(p=>p.key)),[['financial-report']]);
  assert.deepEqual(filterAdminNavigation('no matches'),[]);
});

test('admin search tolerates Persian keyboard variants and grouped capability names',()=>{
 assert.deepEqual(filterAdminNavigation('كسب و كارها').map(g=>g.pages.map(p=>p.key)),[['businesses']]);
 assert.deepEqual(filterAdminNavigation('مدیریت کسب و کار').map(g=>g.pages.map(p=>p.key)),[['users','businesses','categories','services','fields']]);
 assert.deepEqual(filterAdminNavigation('گزارش پيامك').map(g=>g.pages.map(p=>p.key)),[['financial-report']]);
 assert.deepEqual(filterAdminNavigation('financial-report').map(g=>g.pages.map(p=>p.key)),[['financial-report']]);
});
