"""Build a review-only copy of both proposed edits alongside the shipped implementations."""
import argparse
from pathlib import Path
import shutil
import subprocess
from xml.sax.saxutils import escape

here = Path(__file__).resolve().parent
repo = here.parents[2]
parser = argparse.ArgumentParser()
parser.add_argument("output", type=Path)
parser.add_argument("--source", help="Optional local NuGet package feed")
args = parser.parse_args()
dest = args.output.resolve()
dest.mkdir(parents=True, exist_ok=False)

def source(file):
    return subprocess.check_output(["git", "show", f"33d9226f0:{file}"], cwd=repo).decode("utf-8-sig")

def replace(text, before, after):
    if text.count(before) != 1:
        raise ValueError(f"Expected unique expression: {before}")
    return text.replace(before, after)

adapter = source("src/contrib/hosting/Akka.Hosting/Configuration/ConfigurationHoconAdapter.cs")
adapter = replace(adapter, "namespace Akka.Hosting.Configuration", "namespace Review.Hosting")
adapter = replace(adapter, "if (config.IsArray())", """var children = config.GetChildren().ToArray();
            if (children.Length > 0 && children.All(c => int.TryParse(c.Key, out _)))""")
adapter = replace(adapter, "config.GetChildren().OrderBy(c => int.Parse(c.Key))", "children.OrderBy(c => int.Parse(c.Key))")
adapter = replace(adapter, "if (config.IsObject())", "if (children.Length > 0 && config.Value == null)")
adapter = replace(adapter, "foreach (var child in config.GetChildren())\n                {\n                    var value = child.ExpandKey(rootObject, normalizeKeys);\n                    value.AppendValue(child.ToHoconElement(normalizeKeys));\n                }\n                return rootObject;", "foreach (var child in children)\n                {\n                    var value = child.ExpandKey(rootObject, normalizeKeys);\n                    value.AppendValue(child.ToHoconElement(normalizeKeys));\n                }\n                return rootObject;")
adapter = adapter[:adapter.index("        private static bool IsObject(")] + "    }\n}\n"
(dest/"Adapter.cs").write_text(adapter)
folder = "src/core/Akka.Streams/Implementation/"
for name in ("JsonObjectParser", "BufferSegment"):
    text = source(folder + name + ".cs").replace("namespace Akka.Streams.Implementation", "namespace Review.Streams")
    if name == "JsonObjectParser":
        a = text.index("        private static readonly byte LineBreak")
        b = text.index("        private readonly int _maximumObjectLength;", a)
        text = text[:a] + """        private static bool IsWhitespace(byte input) => input is 10 or 13 or 9 or 32;

""" + text[b:]
        text = replace(text, "IsWhitespace(input) && !_inStringExpression", "!_inStringExpression && IsWhitespace(input)")
    (dest/(name+".cs")).write_text(text)
project = repo/"src/contrib/hosting/Akka.Hosting/Akka.Hosting.csproj"
(dest/"Probe.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
  <ItemGroup>
    <PackageReference Include="BenchmarkDotNet" Version="0.15.8" />
    <PackageReference Include="Microsoft.Extensions.Configuration" Version="10.0.0" />
    <ProjectReference Include="{escape(str(project))}" />
  </ItemGroup>
</Project>
""")
shutil.copy(here/"Program.cs", dest)
cmd = ["dotnet","restore","Probe.csproj","-p:NuGetAudit=false","-m:1"]
if args.source:
    cmd += ["--source",args.source]
subprocess.run(cmd, cwd=dest, check=True)
subprocess.run(["dotnet","build","Probe.csproj","--no-restore","-c","Release","-m:1"],cwd=dest,check=True)
