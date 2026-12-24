"""Match the shipped manifest resource names and hashes without running the applications."""
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

from .contents import read, require

POLICY = "eng/contracts/viewer-review.json"
ASSESSMENT = "eng/contracts/vendor/activation-review-2026-12-22.json"
VENDORS = {"scalar": "Scalar.AspNetCore.dll", "swagger": "Swashbuckle.AspNetCore.SwaggerUI.dll"}
ISSUER = "IdentityPlatform.AuthServer"
BFF = "IdentityPlatform.Admin.Bff"


def digest(file):
    return sha256(file.read_bytes()).hexdigest()


def inspect(assemblies):
    """Run the SDK-only reader in a private directory. Keep build output separate from the report."""
    with TemporaryDirectory() as work:
        script = Path(work) / "ReadAssets.cs"
        report = Path(work) / "resources.json"
        shutil.copyfile(Path(__file__).with_name(script.name), script)
        subprocess.run(["dotnet", "run", "--file", script, "--", report, *[p.absolute() for p in assemblies]],
                       timeout=180, check=True, cwd=work, stdout=subprocess.DEVNULL)
        return read(report)


def expected(source):
    """Derive binary localization expectations from this build's intermediates."""
    tokens = source / "src/frontend/IdentityPlatform.DesignTokens"
    ui = source / "src/frontend/IdentityPlatform.Admin.Ui/generated"
    server = source / "src/backend" / ISSUER
    docs = source / "src/backend" / BFF / "Features/Documentation/Assets"
    issuer, bff = {}, {}

    def include(target, prefix, folder, names):
        for name in names:
            target[prefix + "." + name] = digest(folder / name)

    for target in (issuer, bff):
        include(target, "IdentityPlatform.BrowserDocument", tokens, ["browser-document.css"])
    include(issuer, "IdentityPlatform.AccountAssets", tokens, ["tokens.css", "theme.js"])
    include(issuer, "IdentityPlatform.AccountAssets", server / "Features/Accounts/Shared", ["login.css", "login.js"])
    include(bff, "IdentityPlatform.BrowserDocument", tokens, ["theme.js"])
    include(bff, BFF + ".Features.Documentation.Assets", tokens, ["tokens.css"])
    include(bff, BFF + ".Features.Documentation.Assets", docs, ["theme.css", "index.html", "scalar-bootstrap.js", "swagger.js"])
    include(bff, "IdentityPlatform.Admin.Ui", ui, ["app.css", "app.js", "app.js.LEGAL.txt", "appearance.js",
                                                  "index-documentation.html", "index.html", "notices.txt"])
    families = ("AccountText", "Authenticator.VerifyModel", "Federation.StartModel", "OrdinarySession.AccountModel",
                "Passkeys.PasskeyLoginModel", "Registration.StartModel", "SelfService.ForgotModel")
    for family in families:
        name = ISSUER + ".Features.Accounts." + family + ".resources"
        issuer[name] = digest(server / "obj/Release/net10.0" / name)
    return [issuer, bff]


def verify(source, output):
    """Require exact first-party resources and independently reviewed vendor DLL and resource digests."""
    contracts = source / "eng/contracts"
    require(contracts / read(source / POLICY)["selectedPackagesAssessment"] == source / ASSESSMENT)
    renderers = read(source / ASSESSMENT)["renderers"]
    require(renderers.keys() == VENDORS.keys())
    wanted = expected(source)
    paths = [output / "issuer" / (ISSUER + ".dll"), output / "bff" / (BFF + ".dll")]
    for key, file in VENDORS.items():
        record = renderers[key]
        assembly = output / "bff" / file
        require(digest(assembly) == record["assemblySha256"])
        resources = {item["name"]: item["encodedSha256"] for item in record["resources"]}
        require(len(resources) == len(record["resources"]))
        paths.append(assembly)
        wanted.append(resources)
    require(inspect(paths) == wanted)
