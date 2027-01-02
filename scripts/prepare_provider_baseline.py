"""Build the immutable old implementation used by provider compatibility tests; never touch a database."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

from frozen_producer_audit import verify_restore

ROOT = Path(__file__).resolve().parents[1]
BASELINE = "38eb41e06d40b6addbe57e3af839f912645e6dea"
PROJECT = ROOT / "eng/IdentityPlatform.ProviderCompatibility.Baseline/IdentityPlatform.ProviderCompatibility.Baseline.csproj"
SERVICING = PROJECT.parent / "Servicing"


def servicing_digest():
    """Bind the input filenames and bytes to the historical producer launch check."""
    inputs = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in SERVICING.iterdir()}
    return hashlib.sha256(json.dumps(inputs, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def require_frozen_packages(dependencies, locked):
    """Reject any runtime package whose version is absent from the serviced producer lock."""
    expected = {f"{name}/{item['resolved']}".lower()
                for framework in locked["dependencies"].values()
                for name, item in framework.items() if item["type"].lower() != "project"}
    observed = {name.lower() for name, item in dependencies["libraries"].items()
                if item["type"].lower() == "package"}
    if not observed or not observed.issubset(expected):
        raise ValueError("Compatibility producer runtime packages differ from the frozen lock")


def require_checkout():
    """Require the fixed pre-provider implementation, including its original lock files."""
    checkout = ROOT / "work/provider-compatibility-baseline"
    if not checkout.exists():
        subprocess.run(["git", "fetch", "https://github.com/mosesparadise/OpenIdentityAdmin.git", BASELINE], cwd=ROOT, check=True)
        subprocess.run(["git", "worktree", "add", "--detach", str(checkout), BASELINE], cwd=ROOT, check=True)
    observed = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=checkout, text=True).strip()
    dirty = subprocess.check_output(["git", "status", "--porcelain", "--untracked-files=all"], cwd=checkout, text=True)
    if observed != BASELINE or dirty:
        raise ValueError("Frozen compatibility source does not match the required clean checkpoint")
    return checkout


def clear_receipts(evidence):
    """Invalidate launch eligibility before attempting a new checkout or preparation."""
    for name in ("baseline-build.json", "baseline-audit.json"):
        (evidence / name).unlink(missing_ok=True)


def prepare(restore_only=False):
    """Keep all restore and build products separate from previous and ordinary builds."""
    evidence = ROOT / "artifacts/provider-compatibility"
    clear_receipts(evidence)
    checkout = require_checkout()
    inputs = servicing_digest()
    # Keep the old child and its copied assemblies inside the existing coverage boundary.
    outputs = PROJECT.parent / "bin/baseline"
    outputs.mkdir(parents=True, exist_ok=True)
    build = Path(tempfile.mkdtemp(prefix="producer-", dir=outputs))
    keep = False
    try:
        executable = build_producer(checkout, evidence, build, restore_only)
        require_checkout()
        if inputs != servicing_digest():
            raise ValueError("Compatibility servicing inputs changed during preparation")
        if executable is not None:
            publish(evidence, executable, inputs)
            keep = True
    except BaseException:
        clear_receipts(evidence)
        raise
    finally:
        if not keep:
            shutil.rmtree(build)


def build_producer(checkout, evidence, build, restore_only):
    """Audit a fresh locked restore before compiling against the historical source."""
    settings = [f"-p:ProviderCompatibilityBaselineRoot={checkout}", f"-p:ArtifactsPath={build}",
                f"-p:DirectoryPackagesPropsPath={SERVICING / 'Packages.props'}",
                f"-p:DirectoryBuildTargetsPath={SERVICING / 'Locks.targets'}",
                "-p:NuGetAudit=true", "-p:NuGetAuditMode=all", "-p:NuGetAuditLevel=low",
                "-p:TreatWarningsAsErrors=true"]
    environment = {**os.environ, "DOTNET_CLI_UI_LANGUAGE": "en-US"}
    command = ["dotnet", "restore", str(PROJECT), *settings, "--nologo", "--locked-mode", "--force",
               "--no-http-cache", "--configfile", str(ROOT / "NuGet.Config")]
    subprocess.run(command, cwd=ROOT, env=environment, check=True)
    verify_restore(PROJECT, checkout, evidence, build, SERVICING)
    if restore_only:
        return
    subprocess.run(["dotnet", "build", str(PROJECT), *settings, "--no-restore", "--nologo", "-m:1", "-nr:false"],
                   cwd=ROOT, env=environment, check=True)
    executable = build / "bin" / PROJECT.stem / (PROJECT.stem + ".dll")
    dependencies = json.loads(executable.with_suffix(".deps.json").read_text())
    require_frozen_packages(dependencies, json.loads((SERVICING / (PROJECT.stem + ".lock.json")).read_text()))
    if any(name.startswith("IdentityPlatform.Database.") for name in dependencies["libraries"]):
        raise ValueError("Compatibility producer unexpectedly references the new provider implementation")
    return executable


def publish(evidence, executable, inputs):
    """Publish the bounded executable manifest and CI paths only after verification."""
    files = sorted(path for path in executable.parent.rglob("*") if path.is_file())
    if len(files) > 500 or sum(path.stat().st_size for path in files) > 512 * 1024 * 1024:
        raise ValueError("Compatibility executable manifest exceeds its reviewed bounds")
    receipt = {"baseline": BASELINE, "servicingSha256": inputs, "files": {
        path.relative_to(executable.parent).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
        for path in files}}
    (evidence / "baseline-build.json").write_text(json.dumps(receipt, indent=2) + "\n")
    paths = (f"PROVIDER_BASELINE_PRODUCER={executable}\n"
             f"PROVIDER_BASELINE_MANIFEST={evidence / 'baseline-build.json'}\n")
    if os.environ.get("GITHUB_ENV"):
        with open(os.environ["GITHUB_ENV"], "a", encoding="utf-8") as output:
            output.write(paths)
    else:
        print(paths, end="")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--restore-only", action="store_true")
    prepare(parser.parse_args().restore_only)
