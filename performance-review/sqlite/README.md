# Embedded SQLite tagged journal pages

**Try the query-only change first.** The tag join guarantees `t.ordering_id = j.ordering`. Ordering the existing ascending page query by `t.ordering_id` lets SQLite satisfy the ordering through the tag side of the join. With the shipped indexes and a 500-event page, a 1%-frequency tag improved from 17.01 to 4.56 ms after `ANALYZE`. The common tag improved from 1.54 to 1.42 ms. The workload uses the shipped page size. [Query construction](../../src/contrib/persistence/Akka.Persistence.Embedded/Query/QuerySql.cs) · [Page size configuration](../../src/contrib/persistence/Akka.Persistence.Embedded/SqliteReferenceConfig.cs)

| SQLite 3.51.0, page size 500, first page | Current | Order by tag table's ordering ID | Replace tag index and change ordering |
|---|---:|---:|---:|
| Analyzed, common tag | 1.536 ms | 1.423 ms | 1.490 ms |
| Analyzed, rare tag | 17.008 ms | 4.563 ms | 1.651 ms |
| Fresh statistics-free database, common tag | 26.887 ms | 24.852 ms | 1.241 ms |

The composite index is `(tag, ordering_id)`. Existing deployments can add it alongside the original index. With both indexes and the changed query, the analyzed rare-tag page fell from 19.46 to 1.62 ms in a separate run. An almost exhausted page showed negligible improvement. The default DDL has a compatibility test against the Akka.Persistence.Sql layout, and `CREATE INDEX IF NOT EXISTS` would leave an existing index with the old definition in place. A default schema change would need separate migration and compatibility work. [Additional-index run](additional-index-results.txt) · [Schema contract](../../src/contrib/persistence/Akka.Persistence.Embedded.Tests/Schema/ExpectedSchemas.cs)

| 500 tagged writes per transaction, warm in-memory database | Current | Replace index | Add second index |
|---|---:|---:|---:|
| Median batch time | 3.63 ms | 3.84 ms | 4.44 ms |
| Whole database after 106,000 journal events | 29,708,288 B | 30,121,984 B | 31,883,264 B |

Python's SQLite driver executes the production forward-page SQL shape against the same columns, key and indexes. The fixture has 100,000 events across 1,000 IDs, 128-byte payloads, a tag on every event, an additional tag on every hundredth event, and tombstones. Each trial checks every returned column and row order. Each case uses one warmup and nine interleaved timed reads. Measurements include fetching the rows into Python. They exclude Akka actor scheduling, event deserialization, disk and concurrent writes. Results depend on the native SQLite version, planner statistics, and tag distribution. The reverse-offset query needs its own assessment.

```sh
python3 performance-review/sqlite/tag_pages.py
python3 performance-review/sqlite/tag_pages.py --take 500 --include-tail
python3 performance-review/sqlite/tag_pages.py --take 500 --keep-tag-index
python3 performance-review/sqlite/tag_writes.py
```

The output records sample times and `EXPLAIN QUERY PLAN`. [Default-page results](default-page-results.txt) · [50-row pages on 3.43.1](results.txt) · [50-row pages on 3.51.0](results-3.51.txt) · [Write measurements](write-results.txt)
