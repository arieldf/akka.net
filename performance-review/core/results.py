"""Consolidate BenchmarkDotNet full JSON reports. Usage: python3 results.py DIR [DIR ...]"""
import csv
import json
import sys
from pathlib import Path

writer = csv.writer(sys.stdout)
writer.writerow(["run", "class", "method", "params", "mean_ns", "median_ns", "bytes_per_op",
                 "bdn_sample_means_ns"])
for directory in map(Path, sys.argv[1:]):
    reports = sorted((directory / "results").glob("*-report-full.json"))
    if not reports:
        reports = sorted((directory / "results").glob("*-report-full-compressed.json"))
    if not reports:
        raise ValueError(f"No full reports in {directory}")
    for report in reports:
        for bench in json.loads(report.read_text())["Benchmarks"]:
            stats = bench["Statistics"]
            writer.writerow([directory.name, bench["Type"], bench["Method"], bench["Parameters"],
                             round(stats["Mean"], 2), round(stats["Median"], 2),
                             bench["Memory"]["BytesAllocatedPerOperation"],
                             " ".join(f"{v:.2f}" for v in stats["OriginalValues"])])
