"""Measure the cost of replacing the tag index on warm, in-memory batched writes."""
import sqlite3
import statistics
import time

from tag_pages import N, fixture


def main():
    databases = [fixture(False), fixture(True), fixture(True, keep_tag_index=True)]
    times = [[] for _ in databases]
    batch_size = 500
    print(f"SQLite {sqlite3.sqlite_version}, initial rows={N}, write batch={batch_size}")
    for step in range(12):
        first = N + step * batch_size + 1
        rows = [(i, i, 0, str(i % 1000), (i - 1) // 1000 + 1)
                for i in range(first, first + batch_size)]
        tags = [(i, tag, seq, pid) for i, _, _, pid, seq in rows
                for tag in (["common", "rare"] if i % 100 == 0 else ["common"])]
        for position in range(len(databases)):
            idx = (step + position) % len(databases)
            db = databases[idx]
            start = time.perf_counter_ns()
            with db:
                db.executemany("INSERT INTO journal VALUES(?,?,?,?,?,zeroblob(128),'m',9,'writer')", rows)
                db.executemany("INSERT INTO tags VALUES(?,?,?,?)", tags)
            if step > 0:
                times[idx].append((time.perf_counter_ns() - start) / 1e6)
    for name, db, samples in zip(("current", "replacement", "additional"), databases, times):
        assert db.execute("SELECT COUNT(*) FROM journal").fetchone()[0] == N + 12 * batch_size
        size = db.execute("PRAGMA page_size").fetchone()[0] * db.execute("PRAGMA page_count").fetchone()[0]
        print(f"{name}: database_bytes={size}, median_batch_ms={statistics.median(samples):.3f}, "
              + "samples_ms=" + ",".join(f"{t:.3f}" for t in samples))
        db.close()


if __name__ == "__main__":
    main()
