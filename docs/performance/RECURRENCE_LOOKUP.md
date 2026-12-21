# Recurrence lookup optimization (Stage 52)

The latest visit for each business/customer relationship/service is ordered by
visit date, creation UTC and ID descending. A correlated anti-join replaces
the grouped lookup and allows direct revalidation of an individual latest
candidate under the same consent lock. The worker uses keyset paging by provider
due date and ID (all rows with equal due dates are covered), not repeated offset
scans. Two additive indexes support the latest lookup and worker cursor.

## Isolated PostgreSQL 17.12 measurement, 2026-12-21

On a disposable copy of the preceding synthetic migration fixture, insert
20,000 synthetic visits with equal visit date, distinct creation timestamps,
and a unique synthetic service. Run ANALYZE. For the same business, relationship
and service, run `EXPLAIN (ANALYZE, BUFFERS)` on:

```sql
SELECT "Id"
FROM pertime.visits
WHERE "BusinessId" = :business
  AND "CustomerRelationshipId" = :relationship
  AND "BusinessServiceId" = :service
ORDER BY "VisitedOn" DESC, "CreatedUtc" DESC, "Id" DESC
LIMIT 1;
```

| 5 executions | Median database execution time | Plan |
|---|---:|---|
| Before index | 6.639 ms | Existing index scan, 20,000 rows before top selection |
| After actual additive EF migration | 0.079 ms | Index-only scan using ix_visits_latest_lookup, 1 row |

Measured approximately 84× faster for this isolated lookup, not a claim about
end-to-end application latency or all workloads. Existing 20,003 synthetic
visits preserved after migration. Actual PostgreSQL worker regression for 125
latest obligations across multiple 100-row pages with identical due date and
older visits: all 125 alerts generated once, first pass 1,003 ms, retry none.
Further production capacity and concurrent load testing require an authorized
deployment environment and defined traffic targets.
