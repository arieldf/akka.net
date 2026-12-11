"""Build pinned or checkout-based Streams graph comparisons and optionally time them."""
import argparse
import io
import os
import shutil
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path

here = Path(__file__).resolve().parent
repo = here.parents[2]
rev = "33d9226f02982fad4faafcc9002b14b0ff406a9c"
parts = ["Directory.Build.props", "global.json", "src/core/Akka", "src/core/Akka.Streams",
         "src/core/Akka.Serialization.V2", "src/core/Akka.Serialization.V2.Generators", "src/protobuf",
         "NuGet.Config", "README.md", "docs/images/akkalogo.png"]

def change(root, file, before, after):
    path = root / "src/core/Akka.Streams" / file
    source = path.read_text()
    if source.count(before) != 1:
        raise ValueError(f"Expected a unique match in {file}: {before}")
    path.write_text(source.replace(before, after))

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--current", action="store_true",
                    help="Use the three Streams implementation files from the checkout for the second build")
parser.add_argument("--build-only", type=Path, metavar="DIRECTORY",
                    help="Publish both versions to DIRECTORY and stop before timing")
args = parser.parse_args()
variants = ("baseline", "current" if args.current else "candidate")

with tempfile.TemporaryDirectory(prefix="akka-stream-graphs-") as tmp:
    base = Path(tmp)
    output = args.build_only.resolve() if args.build_only else base
    tree = base / "tree"
    tree.mkdir()
    content = subprocess.check_output(["git", "archive", rev, *parts], cwd=repo)
    with tarfile.open(fileobj=io.BytesIO(content)) as archive:
        archive.extractall(tree, filter="data")
    (tree / "probe").mkdir()
    for name in ("Program.cs", "GraphProbe.csproj"):
        shutil.copy(here / name, tree / "probe" / name)

    # The default NuGet config works online. A local source allows offline reproduction.
    restore = ["dotnet", "restore", "probe/GraphProbe.csproj", "-p:NuGetAudit=false", "-m:1", "-nr:false"]
    if "REVIEW_NUGET_SOURCE" in os.environ:
        restore += ["--source", os.environ["REVIEW_NUGET_SOURCE"]]
    subprocess.run(restore, cwd=tree, check=True, stdout=sys.stderr)
    for variant in variants:
        if variant == "current":
            for file in ("Dsl/Framing.cs", "Implementation/Fusing/Ops.cs", "Implementation/Sinks.cs"):
                relative = Path("src/core/Akka.Streams") / file
                shutil.copyfile(repo / relative, tree / relative)
        if variant == "candidate":
            change(tree, "Implementation/Fusing/Ops.cs",
                   "_buffer = _buffer.Drop(_stage._step).ToImmutableList();\n                    if (_buffer.Count == _stage._count)",
                   "_buffer = _stage._step == 1 ? _buffer.RemoveAt(0) : _buffer.Drop(_stage._step).ToImmutableList();\n                    if (_buffer.Count == _stage._count)")
            change(tree, "Dsl/Framing.cs", "_nextPossibleMatch++;", "_nextPossibleMatch = possibleMatchPosition + 1;")
            change(tree, "Implementation/Sinks.cs", "private IImmutableList<T> _buf = ImmutableList<T>.Empty;",
                   "private readonly ImmutableList<T>.Builder _buf = ImmutableList.CreateBuilder<T>();")
            change(tree, "Implementation/Sinks.cs", "_buf = _buf.Add(Grab(_stage.In));", "_buf.Add(Grab(_stage.In));")
            change(tree, "Implementation/Sinks.cs", "_promise.TrySetResult(_buf);", "_promise.TrySetResult(_buf.ToImmutable());")
        subprocess.run(["dotnet", "publish", "probe/GraphProbe.csproj", "--no-restore", "-c", "Release",
                        "-m:1", "-nr:false", "-p:UseSharedCompilation=false", "-p:TreatWarningsAsErrors=false", "-o", str(output / variant)],
                       cwd=tree, check=True, stdout=sys.stderr)

    if args.build_only:
        print(f"Published {variants[0]} and {variants[1]} to {output}", file=sys.stderr)
        sys.exit(0)

    print("variant\tround\tgraph\trepetitions\tus/op\tbytes/op\tchecksum", flush=True)
    for round_id in range(1, 8):
        order = variants if round_id % 2 else reversed(variants)
        for variant in order:
            subprocess.run(["dotnet", str(output / variant / "GraphProbe.dll"), variant, str(round_id)], check=True)
