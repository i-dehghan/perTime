import test from 'node:test';
import assert from 'node:assert/strict';
import {recurrenceUnit,recurrenceUnits,recurrenceLabel,recurrenceMaximum,validRecurrence} from '../src/features/recurrence/domain/recurrence-config.ts';
test('explicit recurrence units retain legacy day defaults and separate amount ranges',()=>{
  assert.deepEqual(recurrenceUnits,['hour','day','month','year']);
  assert.equal(recurrenceUnit(undefined),'day');
  assert.equal(recurrenceLabel('hour'),'ساعت');
  assert.equal(recurrenceLabel('month'),'ماه');
  assert.equal(recurrenceLabel('year'),'سال');
  assert.equal(recurrenceMaximum('month'),120);
  assert.equal(recurrenceMaximum('year'),10);
  assert.equal(validRecurrence(1,'hour'),true);
  assert.equal(validRecurrence(121,'month'),false);
  assert.equal(validRecurrence(11,'year'),false);
  assert.equal(validRecurrence(3650,'day'),true);
  assert.equal(validRecurrence(0,'day'),false);
  assert.equal(validRecurrence(1.5,'hour'),false);
});
