"""Publish the committed product hosts as one fresh, framework-dependent Linux release."""
import argparse
import ctypes
import os
from pathlib import Path
import subprocess
import tarfile
from tempfile import TemporaryDirectory, TemporaryFile
from .contents import HOSTS, validate
from . import assets, manifest

ROOT = Path(__file__).resolve().parents[2]
VENDOR = "eng/contracts/vendor/"
NOTICE = VENDOR + "selected-viewer-notices-2026-12-22.txt"
INPUTS = (assets.POLICY, assets.ASSESSMENT, "src", ".editorconfig", "Directory.Build.props", "Directory.Packages.props",
          "global.json", "NuGet.Config", NOTICE, VENDOR + "swagger-wrapper/feed", VENDOR + "scalar-wrapper/feed")
BUILD_LIMIT = 900


def revision():
    """Pin the source once before archiving so a moving HEAD cannot relabel the build."""
    return subprocess.check_output(["git", "--no-replace-objects", "rev-parse", "--verify", "HEAD^{commit}"],
                                   cwd=ROOT, timeout=30, text=True).strip()


def snapshot(source, commit, inputs=INPUTS):
    """Exclude ignored content even in directories embedded by SDK wildcards."""
    with TemporaryFile() as archive:
        subprocess.run(["git", "--no-replace-objects", "archive", "--format=tar", commit, "--", *inputs],
                       cwd=ROOT, check=True, stdout=archive, timeout=120)
        archive.seek(0)
        with tarfile.open(fileobj=archive, mode="r:") as tree:
            for member in tree:
                if not (member.isfile() or member.isdir()):
                    raise ValueError("Unsupported build input")
                tree.extract(member, source, filter="data")


def build(source, output, roles=HOSTS):
    """Use locked packages and a distinct output directory per executable."""
    for role in roles:
        assembly = HOSTS[role]
        folder = "migrations" if role == "migrator" else "backend"
        project = f"src/{folder}/{assembly}/{assembly}.csproj"
        target = output / role
        for command in (
            ["restore", project, "--locked-mode", "--configfile", "NuGet.Config"],
            ["publish", project, "--no-restore", "-c", "Release", "--self-contained", "false",
             "-p:UseAppHost=false", "-p:UseSharedCompilation=false", "-nr:false", "-o", str(target)],
        ):
            subprocess.run(["dotnet", *command], cwd=source, check=True, timeout=BUILD_LIMIT)
        for suffix in (".dll", ".deps.json", ".runtimeconfig.json"):
            path = target / (assembly + suffix)
            if target.is_symlink() or path.is_symlink() or not path.is_file() or not path.stat().st_size:
                raise ValueError(f"Incomplete {role} publication")


def promote(staged, destination):
    """Linux renameat2 with RENAME_NOREPLACE also protects a concurrently created empty directory."""
    at_fdcwd, no_replace = -100, 1
    rename = ctypes.CDLL(None, use_errno=True).renameat2
    if rename(at_fdcwd, os.fsencode(staged), at_fdcwd, os.fsencode(destination), no_replace):
        error = ctypes.get_errno()
        raise OSError(error, os.strerror(error))


def publish(destination):
    """Stage on the destination filesystem. On failure remove only our private scratch directories."""
    if os.path.lexists(destination):
        raise FileExistsError("Choose a new output directory")
    destination = destination.absolute()
    with TemporaryDirectory() as source, TemporaryDirectory(dir=destination.parent) as staging:
        commit = revision()
        snapshot(Path(source), commit)
        output = Path(staging) / "hosts"
        output.mkdir(mode=0o700)
        build(Path(source), output)
        validate(Path(source), output, HOSTS)
        assets.verify(Path(source), output)
        if (output / "bff/third-party-notices/viewers.txt").read_bytes() != (Path(source) / NOTICE).read_bytes():
            raise ValueError("Viewer attribution mismatch")
        digest = manifest.create(output, commit)
        manifest.verify(output, commit, digest)
        promote(output, destination)
        return commit, digest


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    source_revision, checksum = publish(parser.parse_args().destination)
    print(f"Release revision {source_revision} SHA-256 {checksum}")
