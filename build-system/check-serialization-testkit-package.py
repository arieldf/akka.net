"""Build a clean NuGet consumer against the packages produced by the pack job."""
from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory
from xml.sax.saxutils import quoteattr
import sys

packages = Path(sys.argv[1]).resolve()
dependency_source = sys.argv[2] if len(sys.argv) > 2 else "https://api.nuget.org/v3/index.json"
package, = packages.glob("Akka.Serialization.TestKit.*.nupkg")
version = package.name[len("Akka.Serialization.TestKit."):-len(".nupkg")]

with TemporaryDirectory() as directory:
    consumer = Path(directory)
    (consumer / "NuGet.Config").write_text(f"""<configuration>
  <packageSources>
    <clear />
    <add key="built" value={quoteattr(str(packages))} />
    <add key="external" value={quoteattr(dependency_source)} />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="built"><package pattern="Akka" /><package pattern="Akka.*" /></packageSource>
    <packageSource key="external"><package pattern="Akka.Analyzers" /><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>""")
    (consumer / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Akka.Serialization.TestKit" Version="[{version}]" />
  </ItemGroup>
</Project>""")
    (consumer / "Consumer.cs").write_text("""
public abstract class SerializerTests : Akka.Tests.Serialization.AkkaSerializationSpec
{
    protected SerializerTests() : base(typeof(object)) { }
}
""")
    run(["dotnet", "restore", "--packages", str(consumer / "packages"),
         "--configfile", "NuGet.Config"], cwd=consumer, check=True)
    run(["dotnet", "build", "--no-restore"], cwd=consumer, check=True)
