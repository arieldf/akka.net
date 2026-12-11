"""Replay the distributed probes against pinned and working-tree production assemblies."""
import argparse
import csv
import hashlib
import json
import shutil
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path


HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
REVISION = "33d9226f02982fad4faafcc9002b14b0ff406a9c"
HARNESS = Path("performance-review/rescan/distributed")
MODULES = ("Akka.Cluster.Metrics", "Akka.DistributedData")
CONTRIB = Path("src/contrib/cluster")
RUNNER = "Akka.Cluster.Benchmarks.dll"
OPTIONS = ["-m:1", "-nr:false", "-p:UseSharedCompilation=false",
           "-p:EnableSourceLink=false", "-p:EnableSourceControlManagerQueries=false"]


def hash_file(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def baseline(work, source):
    work.mkdir(parents=True, exist_ok=False)
    tree = work / "tree"
    tree.mkdir()
    parts = ["Directory.Build.props", "NuGet.Config", "global.json", "README.md", "docs/images/akkalogo.png",
             "src/protobuf", *(str(CONTRIB / module) for module in MODULES)]
    parts += ["src/core/" + name for name in ("Akka", "Akka.Streams", "Akka.Cluster", "Akka.Coordination",
                                              "Akka.Remote", "Akka.Serialization.V2", "Akka.Serialization.V2.Generators")]
    with tempfile.TemporaryFile() as archive:
        subprocess.run(["git", "archive", REVISION, *parts], cwd=REPO, stdout=archive, check=True)
        archive.seek(0)
        with tarfile.open(fileobj=archive) as files:
            files.extractall(tree, filter="data")

    (tree / HARNESS).mkdir(parents=True)
    for pattern in ("*.cs", "*.csproj", "*.py"):
        for file in (REPO / HARNESS).glob(pattern):
            shutil.copyfile(file, tree / HARNESS / file.name)
    project = HARNESS / "Distributed.csproj"
    restore = ["dotnet", "restore", project, "-p:NuGetAudit=false", *OPTIONS]
    if source:
        restore += ["--source", source]
    subprocess.run(restore, cwd=tree, check=True)
    subprocess.run(["dotnet", "publish", project, "--no-restore", "-c", "Release", *OPTIONS,
                    "-o", work / "baseline"], cwd=tree, check=True)
    subprocess.run(["dotnet", work / "baseline" / RUNNER, "verify"], cwd=work, check=True)


def patched(work):
    tree = work / "tree"
    out = work / "patched"
    shutil.copytree(work / "baseline", out)
    sources = {}
    for module in MODULES:
        project_dir = CONTRIB / module
        # Overlay just this library's working-tree changes, keeping the dependency graph pinned.
        tracked = subprocess.check_output(["git", "diff", "--name-only", "-z", REVISION, "--", project_dir], cwd=REPO)
        added = subprocess.check_output(["git", "ls-files", "-z", "--others", "--exclude-standard", "--", project_dir], cwd=REPO)
        paths = set((tracked + added).decode().split("\0")) - {""}
        if not paths:
            raise RuntimeError(f"No edits to validate in {project_dir}")
        for name in sorted(paths):
            destination = tree / name
            if (REPO / name).is_file():
                destination.parent.mkdir(exist_ok=True, parents=True)
                shutil.copyfile(REPO / name, destination)
                sources[name] = hash_file(destination)
            else:
                destination.unlink()
                sources[name] = None
        subprocess.run(["dotnet", "build", project_dir / (module + ".csproj"), "-c", "Release",
                        "--no-restore", *OPTIONS], cwd=tree, check=True)
        build = tree / project_dir / "bin/Release/net10.0"
        for ext in (".dll", ".pdb"):
            shutil.copy2(build / (module + ext), out / (module + ext))
        if hash_file(out / (module + ".dll")) == hash_file(work / "baseline" / (module + ".dll")):
            raise RuntimeError(f"{module} binary is identical across revisions")

    (work / "versions.json").write_text(json.dumps({
        "baseline": REVISION, "patched_files_sha256": sources,
        "assemblies_sha256": {variant: {name: hash_file(work / variant / name)
                                        for name in (RUNNER, *(m + ".dll" for m in MODULES))}
                              for variant in ("baseline", "patched")},
    }, indent=2) + "\n")
    subprocess.run(["dotnet", out / RUNNER, "verify"], cwd=work, check=True)


def measure_pairs(work, options, expected):
    artifacts = []
    for run, order in enumerate((("baseline", "patched"), ("patched", "baseline")), 1):
        for variant in order:
            target = work / f"pair-{run}-{variant}"
            target.mkdir()
            print(f"Measuring {target.name}", flush=True)
            with (target / "process.log").open("w") as log:
                subprocess.run(["dotnet", work / variant / RUNNER, *options, "--artifacts", target, "--exporters", "json"],
                               cwd=work, stdout=log, stderr=subprocess.STDOUT, check=True)
            reports = [b for f in (target / "results").glob("*full*.json")
                       for b in json.loads(f.read_text())["Benchmarks"]]
            successful = {(b["Type"], b["Method"], b["Parameters"]) for b in reports
                          if b["Statistics"] and b["Statistics"]["Mean"] > 0
                          and b["Statistics"]["OriginalValues"] and b["Memory"]["BytesAllocatedPerOperation"] >= 0}
            if len(reports) != len(expected) or successful != expected:
                raise RuntimeError(f"Incomplete benchmark results in {target}")
            artifacts.append(target)
    with (work / "results.csv").open("w") as f:
        subprocess.run([sys.executable, HERE.parent / "core/results.py", *artifacts], stdout=f, check=True)


def measure(work):
    expected = {("CounterWrites", "Current", f"ContributingNodes={n}") for n in (1, 16, 128)}
    expected |= {("AdaptiveSelections", "Current", f"RouteeCount={n}&ReplaceEachCall={replace}")
                 for n in (4, 64) for replace in ("True", "False")}
    measure_pairs(work, ["--filter", "*AdaptiveSelections.Current", "*CounterWrites.Current"], expected)


def dispatch(work):
    source = REPO / "src/benchmark/Akka.Cluster.Benchmarks/bin/Release/net10.0"
    module = "Akka.Cluster.Metrics.dll"
    if not (source / RUNNER).is_file():
        raise FileNotFoundError(f"Build the Release cluster benchmark project first: {source / RUNNER}")
    paired = work / "dispatch"
    paired.mkdir()
    shutil.copytree(source, paired / "baseline")
    shutil.copytree(paired / "baseline", paired / "patched")
    versions = json.loads((work / "versions.json").read_text())
    for variant in ("baseline", "patched"):
        library = work / variant / module
        if hash_file(library) != versions["assemblies_sha256"][variant][module]:
            raise RuntimeError(f"Assembly differs from prepared revision: {library}")
        shutil.copy2(library, paired / variant / module)
    expected = {("AdaptiveRoutingBenchmarks", "Deliver", f"RouteeCount={n}") for n in (4, 64)}
    measure_pairs(paired, ["--filter", "*AdaptiveRoutingBenchmarks.Deliver", "--inProcess",
                           "--warmupCount", "3", "--iterationCount", "7", "--iterationTime", "100"], expected)


def churn(work):
    out = work / "churn"
    shutil.copytree(HERE / "churn", out, ignore=shutil.ignore_patterns("bin", "obj"))
    subprocess.run(["dotnet", "build", "ChurnControl.csproj", "-c", "Release", "-p:NuGetAudit=false",
                    f"-p:ReviewAssemblies={work / 'baseline'}", *OPTIONS], cwd=out, check=True)
    for variant in ("baseline", "patched"):
        shutil.copy2(out / "bin/Release/net10.0/ChurnControl.dll", work / variant)
    rows = []
    for pair, order in enumerate((("baseline", "patched"), ("patched", "baseline")), 1):
        for variant in order:
            folder = work / variant
            output = out / f"pair-{pair}-{variant}.csv"
            subprocess.run(["dotnet", "exec", "--depsfile", folder / "Akka.Cluster.Benchmarks.deps.json",
                            "--runtimeconfig", folder / "Akka.Cluster.Benchmarks.runtimeconfig.json",
                            folder / "ChurnControl.dll", output, str(pair), variant], cwd=out, check=True)
            with output.open() as f:
                batch = list(csv.DictReader(f))
            if (len(batch) != 12 or any(float(r["warmup_seconds"]) < 4 or float(r["ns_per_selection"]) <= 0
                                        or float(r["bytes_per_selection"]) <= 0 for r in batch)):
                raise RuntimeError(f"Incomplete churn control in {output}")
            rows.extend(batch)
    with (out / "results.csv").open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage", choices=("baseline", "patched", "measure", "dispatch", "churn"))
    parser.add_argument("directory", type=Path)
    parser.add_argument("--source", help="Optional NuGet source for the baseline restore")
    args = parser.parse_args()
    work = args.directory.resolve()
    if args.stage == "baseline":
        baseline(work, args.source)
    elif args.stage == "patched":
        patched(work)
    elif args.stage == "dispatch":
        dispatch(work)
    elif args.stage == "churn":
        churn(work)
    else:
        measure(work)
