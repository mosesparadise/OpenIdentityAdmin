"""Build verified product images on the local Linux Docker engine without mutable tags or registry writes."""
import argparse
import json
import os
import stat
from pathlib import Path
import re
import shutil
import subprocess
from tempfile import TemporaryDirectory

from . import manifest
from .contents import HOSTS, require

BASE = "mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7"
USER = "1654:1654"
BUILD_TIMEOUT = 300
DOCKER = ["docker", "--context", "default"]


def recipe(role, revision, digest):
    """Only fixed role metadata and already validated hexadecimal values enter the Dockerfile."""
    return f"""FROM {BASE}
WORKDIR /app
COPY --chown=0:0 . /app/
LABEL org.opencontainers.image.revision="{revision}" \\
      org.opencontainers.image.base.digest="{BASE.split('@')[1]}" \\
      org.openidentity.role="{role}" \\
      org.openidentity.release="{digest}"
USER {USER}
ENTRYPOINT ["dotnet", "{HOSTS[role]}.dll"]
"""


def raise_error(error):
    """Do not silently omit inaccessible build inputs."""
    raise error


def stage(root, copy, revision, digest):
    """Normalize modes without propagating source ownership, xattrs or the worker's umask."""
    manifest.verify(root, revision, digest)
    copy.mkdir()
    for directory, children, files in os.walk(root, onerror=raise_error):
        destination = copy / Path(directory).relative_to(root)
        for name in children:
            require(stat.S_ISDIR((Path(directory) / name).lstat().st_mode))
            (destination / name).mkdir(mode=0o700)
        for name in files:
            item = Path(directory) / name
            manifest.regular(item)
            shutil.copyfile(item, destination / name, follow_symlinks=False)
    manifest.verify(copy, revision, digest)
    for path in copy.rglob("*"):
        path.chmod(0o755 if path.is_dir() else 0o444)


def build(root, revision, digest):
    """Load in sequence. Only report a complete set. Other builds may already share layers or IDs."""
    require(not any(os.environ.get(name) for name in ("DOCKER_HOST", "BUILDKIT_HOST")))
    ids = {}
    with TemporaryDirectory() as temporary:
        work = Path(temporary)
        copy = work / "package"
        stage(root, copy, revision, digest)
        for role in HOSTS:
            result = work / (role + ".iid")
            command = [*DOCKER, "buildx", "build", "--builder", "default", "--load",
                       "--network=none", "--platform", "linux/amd64", "--iidfile", str(result),
                       "--file", "-", str(copy / role)]
            subprocess.run(command, input=recipe(role, revision, digest), text=True,
                           stdout=subprocess.DEVNULL, timeout=BUILD_TIMEOUT, check=True)
            image = result.read_text().strip()
            require(re.fullmatch("sha256:[0-9a-f]{64}", image) and image not in ids.values())
            ids[role] = image
    return {"revision": revision, "digest": digest, "images": ids}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    print(json.dumps(build(args.directory, args.revision, args.digest), sort_keys=True))
