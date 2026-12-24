"""Check the packaged .NET runtime and database graph, independently of successful compilation."""
import json
from pathlib import Path
from xml.etree import ElementTree

REPORT = "release.json"
HOSTS = {
    "issuer": "IdentityPlatform.AuthServer",
    "api": "IdentityPlatform.Admin.Api",
    "bff": "IdentityPlatform.Admin.Bff",
    "worker": "IdentityPlatform.Worker",
    "migrator": "IdentityPlatform.Migrator",
}
PROVIDERS = {
    "IdentityPlatform.Database.PostgreSql": ("Npgsql.EntityFrameworkCore.PostgreSQL", "Npgsql"),
    "IdentityPlatform.Database.SqlServer": ("Microsoft.EntityFrameworkCore.SqlServer", "Microsoft.Data.SqlClient"),
}
MIGRATIONS = {"IdentityPlatform.Migrations.PostgreSql", "IdentityPlatform.Migrations.SqlServer"}
TARGET = ".NETCoreApp,Version=v10.0"


def require(condition):
    """Avoid including paths, configuration values or untrusted metadata in errors."""
    if not condition:
        raise ValueError("Unexpected published host contents")


def unique(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs))
    return result


def read(path):
    return json.loads(path.read_bytes(), object_pairs_hook=unique)


def check_settings(project, target, role):
    settings = target / "appsettings.json"
    require(settings.read_bytes() == (project / settings.name).read_bytes())
    values = read(settings)
    levels = {"Microsoft.EntityFrameworkCore": "None", "Default": "Information"}
    keys = {"Logging"}
    if role != "migrator":
        levels.update({"Default": "Warning", "Microsoft.AspNetCore.Hosting.Diagnostics": "None"})
        keys.add("AllowedHosts")
        require(values["AllowedHosts"] == "*")  # Placeholder. The runtime must supply the restricted host.
    keys.update({"api": {"UserClaims", "ApiContracts"}, "bff": {"Documentation", "ApiContracts"}}.get(role, ()))
    require(set(values) == keys and values["Logging"] == {"LogLevel": levels})


def check_runtime(source, target, assembly):
    props = ElementTree.parse(source / "Directory.Build.props")
    version = props.findtext("PropertyGroup/RuntimeFrameworkVersion")
    require(version and version.startswith("10.0."))
    config = read(target / (assembly + ".runtimeconfig.json"))
    options = config["runtimeOptions"]
    require(set(config) == {"runtimeOptions"} and set(options) == {"tfm", "frameworks", "configProperties"})
    expected = [{"name": name, "version": version} for name in ("Microsoft.NETCore.App", "Microsoft.AspNetCore.App")]
    require(options["tfm"] == "net10.0" and options["frameworks"] == expected)
    properties = options["configProperties"]
    require(properties["System.Reflection.Metadata.MetadataUpdater.IsSupported"] is False)
    require(properties["System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization"] is False)


def check_graph(target, assembly, migrator):
    deps = read(target / (assembly + ".deps.json"))
    require(deps["runtimeTarget"]["name"] == TARGET and set(deps["targets"]) == {TARGET})
    graph = deps["targets"][TARGET]
    packages = unique([(key.split("/")[0], key) for key in graph])

    def runtime(name, parent=None):
        key = packages[name]
        if parent:
            require(key == name + "/" + parent["dependencies"][name])
        node = graph[key]
        dll = name + ".dll"
        require(any(Path(file).name == dll for file in node["runtime"]))
        require((target / dll).is_file() and (target / dll).stat().st_size > 0)
        return node

    host = runtime(assembly)
    for provider, (adapter, driver) in PROVIDERS.items():
        node = runtime(driver, runtime(adapter, runtime(provider, host)))
        if driver == "Microsoft.Data.SqlClient":
            unix = [name for name, meta in node["runtimeTargets"].items()
                    if meta.get("rid") == "unix" and meta.get("assetType") == "runtime"]
            require(len(unix) == 1 and unix[0].startswith("runtimes/unix/lib/") and ".." not in Path(unix[0]).parts)
            require(Path(unix[0]).name == driver + ".dll" and (target / unix[0]).is_file() and (target / unix[0]).stat().st_size)
    require(MIGRATIONS.intersection(packages) == (MIGRATIONS if migrator else set()))
    if migrator:
        for name in MIGRATIONS:
            runtime(name, host)


def check_files(target, assembly, role):
    extras = {"appsettings.json", assembly + ".runtimeconfig.json", assembly + ".deps.json"}
    if role != "migrator":
        extras.update({"web.config", assembly + ".staticwebassets.endpoints.json"})
    if role == "bff":
        extras.add("third-party-notices/viewers.txt")
    product = {assembly, "IdentityPlatform.Infrastructure", "IdentityPlatform.Core",
               "IdentityPlatform.Database.Abstractions", *PROVIDERS}
    product.update(MIGRATIONS if role == "migrator" else {"IdentityPlatform.ServiceDefaults"})
    require(target.is_dir() and not target.is_symlink())
    for item in target.rglob("*"):
        require(not item.is_symlink())
        if item.is_dir():
            continue
        require(item.is_file() and item.stat().st_size)
        relative = item.relative_to(target).as_posix()
        if item.name.lower().startswith("identityplatform.") and item.suffix in (".dll", ".pdb"):
            require(item.parent == target and item.stem in product)
        if item.suffix not in (".dll", ".pdb", ".so", ".dylib"):
            require(relative in extras)
            extras.remove(relative)
    require(not extras and all((target / (name + ".dll")).is_file() for name in product))


def validate(source, output, hosts, *, published=False):
    """Require all five packaged roles before atomic publication."""
    try:
        expected = set(hosts) | ({REPORT} if published else set())
        require(not output.is_symlink() and {p.name for p in output.iterdir()} == expected)
        for role, name in hosts.items():
            target = output / role
            family = "migrations" if role == "migrator" else "backend"
            check_files(target, name, role)
            check_settings(source / "src" / family / name, target, role)
            check_runtime(source, target, name)
            check_graph(target, name, role == "migrator")
    except (OSError, ValueError, TypeError, AttributeError, KeyError, ElementTree.ParseError):
        raise ValueError("Product package validation failed") from None
