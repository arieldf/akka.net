"""Build clean NuGet consumers against the packages produced by the pack job."""
import sys
from pathlib import Path
from subprocess import run
from tempfile import TemporaryDirectory
from xml.etree import ElementTree
from xml.sax.saxutils import quoteattr
from zipfile import ZipFile

packages = Path(sys.argv[1]).resolve()
dependency_source = sys.argv[2] if len(sys.argv) > 2 else "https://api.nuget.org/v3/index.json"
package_ids = ("Akka.Serialization.TestKit", "Akka.Serialization.TestKit.Xunit2")


def packed_version(package_id):
    versions = []
    for package in packages.glob(f"{package_id}.*.nupkg"):
        if package.name.endswith(".symbols.nupkg"):
            continue
        with ZipFile(package) as archive:
            manifest = f"{package_id}.nuspec"
            if manifest in archive.namelist():
                root = ElementTree.fromstring(archive.read(manifest))
                versions.append(root.findtext("{*}metadata/{*}version"))
    if len(versions) != 1 or not versions[0]:
        raise ValueError(f"Expected one packed version of {package_id}, found {versions!r}")
    return versions[0]


def build_consumer(package_id, version):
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
    <PackageReference Include="{package_id}" Version="[{version}]" />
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


for package_id in package_ids:
    build_consumer(package_id, packed_version(package_id))
