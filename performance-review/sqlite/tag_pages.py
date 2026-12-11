"""Compare the embedded read journal's tagged-page query on the existing and a composite index."""
import argparse
import random
import sqlite3
import statistics
import time

N = 100_000
SELECT = """SELECT j.ordering, j.created, j.deleted, j.persistence_id, j.sequence_number,
j.message, j.manifest, j.identifier, j.writer_uuid,
(SELECT group_concat(t2.tag, char(31)) FROM tags t2 WHERE t2.ordering_id = j.ordering)
FROM journal j JOIN tags t ON t.ordering_id = j.ordering
WHERE t.ordering_id > ? AND t.ordering_id <= ? AND j.deleted = 0 AND t.tag = ?
ORDER BY {} LIMIT ?"""
INDEX = "CREATE INDEX tags_by_tag ON tags(tag{})"


def fixture(compound, keep_tag_index=False):
    db = sqlite3.connect(":memory:")
    db.executescript("""
    CREATE TABLE journal(ordering INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, created BigInt NOT NULL,
        deleted Bit NOT NULL, persistence_id NVarChar(255) NOT NULL, sequence_number BigInt NOT NULL,
        message VarBinary NOT NULL, manifest NVarChar(500), identifier INTEGER, writer_uuid NVarChar(128));
    CREATE UNIQUE INDEX journal_uq ON journal(persistence_id,sequence_number);
    CREATE INDEX journal_created ON journal(created);
    CREATE INDEX journal_seq ON journal(sequence_number);
    CREATE TABLE tags(ordering_id INTEGER NOT NULL,tag NVarChar(64) NOT NULL,sequence_nr INTEGER NOT NULL,
        persistence_id NVarChar(255) NOT NULL,PRIMARY KEY(ordering_id,tag));
    CREATE INDEX tags_pid_seq ON tags(persistence_id,sequence_nr);
    """)
    db.execute(INDEX.format(", ordering_id" if compound else ""))
    if compound and keep_tag_index:
        db.execute("CREATE INDEX original_tag_only ON tags(tag)")
    db.executemany("INSERT INTO journal VALUES(?,?,?,?,?,zeroblob(128),'m',9,'writer')",
                   ((i, i, i % 101 == 0, str(i % 1000), (i - 1) // 1000 + 1)
                    for i in range(1, N + 1)))
    db.executemany("INSERT INTO tags VALUES(?,?,?,?)",
                   ((i, tag, (i - 1) // 1000 + 1, str(i % 1000)) for i in range(1, N + 1)
                    for tag in (["common", "rare"] if i % 100 == 0 else ["common"])))
    db.commit()
    return db


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--take", type=int, default=50)
    parser.add_argument("--include-tail", action="store_true")
    parser.add_argument("--keep-tag-index", action="store_true",
                        help="Keep the shipped index alongside the composite index")
    options = parser.parse_args()
    offsets = (0, 90_000, N - 1) if options.include_tail else (0, 90_000)
    print(f"SQLite {sqlite3.sqlite_version}, {N} events / 1000 IDs, 128-byte payload, warm in-memory databases, take={options.take}, keep_tag_index={options.keep_tag_index}")
    baseline, compound = fixture(False), fixture(True, options.keep_tag_index)
    for analyzed in (False, True):
        if analyzed:
            for db in (baseline, compound):
                db.execute("ANALYZE")
        for tag in ("common", "rare"):
            for offset in offsets:
                args = (offset, N, tag, options.take)
                trials = [
                    ("current", baseline, SELECT.format("j.ordering")),
                    ("order-only", baseline, SELECT.format("t.ordering_id")),
                    ("index-only", compound, SELECT.format("j.ordering")),
                    ("both", compound, SELECT.format("t.ordering_id")),
                ]
                expected = baseline.execute(trials[0][2], args).fetchall()
                samples = {name: [] for name, _, _ in trials}
                plans = {name: [row[-1] for row in db.execute("EXPLAIN QUERY PLAN " + sql, args)]
                         for name, db, sql in trials}
                for rep in range(10):
                    random.Random(rep).shuffle(trials)
                    for name, db, sql in trials:
                        start = time.perf_counter_ns()
                        rows = db.execute(sql, args).fetchall()
                        elapsed = time.perf_counter_ns() - start
                        assert rows == expected
                        if rep:
                            samples[name].append(elapsed / 1e6)
                for name in samples:
                    print(f"analyze={analyzed!s:<5} tag={tag:<6} offset={offset:<5} {name:<11}"
                          f" median_ms={statistics.median(samples[name]):8.3f} samples_ms="
                          + ",".join(f"{t:.3f}" for t in samples[name]) + " | " + " / ".join(plans[name]))
    baseline.close()
    compound.close()


if __name__ == "__main__":
    main()
