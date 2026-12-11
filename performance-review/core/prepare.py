"""Build isolated Akka benchmark runners without modifying the checkout."""
import argparse
from pathlib import Path
import shutil
import subprocess
import tarfile
import tempfile

BASELINE = "33d9226f02982fad4faafcc9002b14b0ff406a9c"
DRIVER = Path(__file__).resolve().parent


def export_baseline(repo, root):
    # Archive tracked files from the original review even if HEAD or the checkout has changed.
    with tempfile.TemporaryFile() as archive:
        subprocess.run(["git", "-C", str(repo), "archive", BASELINE,
                        "Directory.Build.props", "src/core/Akka"], stdout=archive, check=True)
        archive.seek(0)
        with tarfile.open(fileobj=archive) as entries:
            entries.extractall(root, filter="data")
    (root / "src/core/Akka").rename(root / "Akka")


def replace(path, before, after):
    content = path.read_text(encoding="utf-8")
    assert content.count(before) == 1, (path, before)
    path.write_text(content.replace(before, after), encoding="utf-8")


def apply_review_candidates(akka):
    file = akka / "Delivery/Internal/ProducerControllerImpl.cs"
    for name in ("chunks", "CurrentState.RemainingChunks"):
        text = file.read_text(encoding="utf-8")
        before = f"{name}.Skip(1).ToImmutableList()"
        assert text.count(before) == 2
        file.write_text(text.replace(before, f"{name}.RemoveAt(0)"), encoding="utf-8")
    file = akka / "Util/StringLike.cs"
    replace(file, 'var sb = new StringBuilder("^");', 'return CreateMatcher(pattern, caseSensitive).IsMatch(text);\n        }\n\n        internal static Regex CreateMatcher(string pattern, bool caseSensitive = false)\n        {\n            var sb = new StringBuilder("^");')
    replace(file, 'RegexOptions.IgnoreCase).IsMatch(text);', 'RegexOptions.IgnoreCase);')
    file = akka / "Actor/ActorSelection.cs"
    replace(file, 'var matchingChildren = refWithCell.Children', 'System.Text.RegularExpressions.Regex matcher = null;\n                                var matchingChildren = refWithCell.Children')
    replace(file, 'c.Path.Name.Like(pattern.PatternStr)', '(matcher ??= WildcardMatch.CreateMatcher(pattern.PatternStr)).IsMatch(c.Path.Name)')
    file = akka / "Routing/ConsistentHashRouter.cs"
    replace(file, 'if (oldRoutees == null || !routees.SequenceEqual(oldRoutees))', 'if (ReferenceEquals(routees, oldRoutees)) return oldConsistentHash;\n\n                if (oldRoutees == null || !routees.SequenceEqual(oldRoutees))')
    file = akka / "Configuration/Hocon/HoconValue.cs"
    replace(file, 'string concat = string.Join("", Values.Select(l => l.GetString())).Trim();', 'string concat = Values.Count == 1\n                ? (Values[0].GetString() ?? string.Empty).Trim()\n                : string.Join("", Values.Select(l => l.GetString())).Trim();')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repo", type=Path)
    parser.add_argument("work", type=Path)
    parser.add_argument("source", nargs="?", help="optional NuGet package source")
    parser.add_argument("--working-tree", action="store_true",
                        help="build the candidate from the current checkout")
    args = parser.parse_args()
    repo, work = args.repo.resolve(), args.work.resolve()

    for variant in ("before", "after"):
        root = work / variant
        root.mkdir(parents=True)
        if variant == "after" and args.working_tree:
            shutil.copytree(repo / "src/core/Akka", root / "Akka", ignore=shutil.ignore_patterns("bin", "obj"))
            shutil.copy(repo / "Directory.Build.props", root)
        else:
            export_baseline(repo, root)
            if variant == "after":
                apply_review_candidates(root / "Akka")
        runner = root / "Runner"
        runner.mkdir()
        shutil.copy(DRIVER / "Program.cs", runner)
        shutil.copy(DRIVER / "Runner.csproj", runner)

        restore = ["dotnet", "restore", str(runner / "Runner.csproj"), "-p:NuGetAudit=false"]
        if args.source:
            restore.extend(["--source", args.source])
        subprocess.run(restore, check=True)
        subprocess.run(["dotnet", "build", str(runner / "Runner.csproj"), "--no-restore", "-c", "Release",
                        "-p:EnableSourceLink=false", "-p:EnableSourceControlManagerQueries=false",
                        "-p:EmbedUntrackedSources=false", "-p:TreatWarningsAsErrors=false",
                        f"-p:Candidate={str(variant == 'after').lower()}"], check=True)


if __name__ == "__main__":
    main()
