"""Build both versions of the real timeline collector from the reviewed revision."""
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from xml.sax.saxutils import escape

here = Path(__file__).resolve().parent
repo = here.parents[1]
def source(name):
    path = "src/core/Akka.MultiNode.TestAdapter/Internal/Sinks/" + name
    return subprocess.check_output(["git", "show", "33d9226f:"+path], cwd=repo, text=True)

with tempfile.TemporaryDirectory() as tmp:
    root = Path(tmp)
    baseline = source("TimelineLogCollectorActor.cs")
    start = baseline.index("            private bool TryParseLogLevel(")
    end = baseline.index("        public class NodeInfo", start)
    candidate = baseline[:start] + """
            private static readonly Dictionary<string, LogLevel> Levels = Enum.GetValues<LogLevel>()
                .ToDictionary(level => level.ToString(), StringComparer.OrdinalIgnoreCase);

            private static bool TryParseLogLevel(string str, out LogLevel level)
                => Levels.TryGetValue(str + "Level", out level);
        }

""" + baseline[end:]
    ns = "Akka.MultiNode.TestAdapter.Internal.Sinks"
    (root / "Baseline.cs").write_text(baseline)
    (root / "Candidate.cs").write_text(candidate.replace("namespace " + ns, "using Akka;\nusing " + ns + ";\nnamespace ProbeVariant"))
    (root / "SpecLog.cs").write_text(source("SpecLog.cs"))
    shutil.copy(here / "Program.cs", root)
    akka = escape(str(repo / "src/core/Akka/Akka.csproj"))
    (root / "Probe.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><ProjectReference Include="{akka}" /></ItemGroup></Project>""")
    command = ["dotnet", "restore", "Probe.csproj", "-m:1", "-nr:false", "-p:NuGetAudit=false"]
    if "REVIEW_NUGET_SOURCE" in os.environ:
        command += ["--source", os.environ["REVIEW_NUGET_SOURCE"]]
    subprocess.run(command, cwd=root, check=True, stdout=sys.stderr)
    subprocess.run(["dotnet", "build", "--no-restore", "-c", "Release", "-m:1", "-nr:false",
                    "-p:UseSharedCompilation=false"], cwd=root, check=True, stdout=sys.stderr)
    subprocess.run(["dotnet", "bin/Release/net10.0/Probe.dll"], cwd=root, check=True)
