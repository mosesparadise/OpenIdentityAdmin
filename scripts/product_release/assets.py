"""Match the shipped manifest resource names and hashes without running the applications."""
from hashlib import sha256
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

from .contents import read, require

POLICY = "eng/contracts/viewer-review.json"
ASSESSMENT = "eng/contracts/vendor/activation-review-2026-12-30.json"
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


def browser(source):
    """Return the browser resources reproducible from the committed tree alone."""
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
    return [issuer, bff]


def localization_names():
    families = ("AccountText", "Authenticator.VerifyModel", "Federation.StartModel", "OrdinarySession.AccountModel",
                "Passkeys.PasskeyLoginModel", "Registration.StartModel", "SelfService.ForgotModel")
    return {ISSUER + ".Features.Accounts." + family + ".resources" for family in families}


def expected(source):
    """Derive binary localization expectations from this build's intermediates."""
    issuer, bff = browser(source)
    server = source / "src/backend" / ISSUER
    for name in localization_names():
        issuer[name] = digest(server / "obj/Release/net10.0" / name)
    return [issuer, bff]


def compare(source, output, wanted):
    """Verify vendor assemblies and return their full embedded resource sets alongside the two hosts."""
    wanted = list(wanted)
    contracts = source / "eng/contracts"
    require(contracts / read(source / POLICY)["selectedPackagesAssessment"] == source / ASSESSMENT)
    renderers = read(source / ASSESSMENT)["renderers"]
    require(renderers.keys() == VENDORS.keys())
    paths = [output / "issuer" / (ISSUER + ".dll"), output / "bff" / (BFF + ".dll")]
    for key, file in VENDORS.items():
        record = renderers[key]
        assembly = output / "bff" / file
        require(digest(assembly) == record["assemblySha256"])
        resources = {item["name"]: item["encodedSha256"] for item in record["resources"]}
        require(len(resources) == len(record["resources"]))
        paths.append(assembly)
        wanted.append(resources)
    return inspect(paths), wanted


def verify(source, output):
    """Require exact first-party resources and independently reviewed vendor DLL and resource digests."""
    actual, wanted = compare(source, output, expected(source))
    require(actual == wanted)
