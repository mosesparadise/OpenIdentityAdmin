"""Verify immutable local image receipts, configuration, base layer prefix and the complete /app payload."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import tarfile
from tempfile import TemporaryDirectory, TemporaryFile

from . import images, manifest, system
from .contents import HOSTS, read, require

PIN = read(Path(__file__).with_name("aspnet-base.json"))
LIMIT = 120
MAX_APP_ARCHIVE = 256 * 1024 * 1024


def check_config(info, role, receipt):
    """Compare the built image with the reviewed Linux AMD64 base and fixed command."""
    require(info["Id"] == receipt["images"][role])
    require(info["Os"] + "/" + info["Architecture"] == PIN["platform"])
    require(PIN["base"].split("@")[1] == images.BASE.split("@")[1])
    layers = info["RootFS"]["Layers"]
    require(layers[:-2] == PIN["layers"])
    config = info["Config"]
    require(config["User"] == images.USER and config["WorkingDir"] == "/app")
    require(config["Entrypoint"] == ["dotnet", HOSTS[role] + ".dll"])
    require(not any(config.get(field) for field in ("Cmd", "Volumes", "Healthcheck", "OnBuild", "Shell")))
    require(config["Env"] == PIN["environment"])
    require(config["Labels"] == {
        **PIN["labels"],
        "org.opencontainers.image.revision": receipt["revision"],
        "org.opencontainers.image.base.digest": PIN["base"].split("@")[1],
        "org.openidentity.role": role,
        "org.openidentity.release": receipt["digest"],
    })


def check_archive(stream, folder):
    """Read bytes only for expected regular files. Never extract or follow names supplied by Docker."""
    expected = {"app": None}
    for entry in manifest.entries(folder.parent, folder):
        name = entry.get("file", entry.get("directory"))
        expected["app/" + name.removeprefix(folder.name + "/")] = entry if "file" in entry else None
    with tarfile.open(fileobj=stream, mode="r|") as archive:
        for item in archive:
            require(item.name in expected and item.uid == item.gid == 0)
            file = expected.pop(item.name)
            if file is None:
                require(item.isdir() and item.mode == 0o755 and item.size == 0)
                continue
            require(item.type in (tarfile.REGTYPE, tarfile.AREGTYPE) and not item.issparse() and item.mode == 0o444)
            require(item.size == file["bytes"])
            with archive.extractfile(item) as binary:
                require(hashlib.file_digest(binary, "sha256").hexdigest() == file["sha256"])
    require(not expected)


def command(*args, cap=None, **options):
    """Do not inject the build worker's Docker client proxy settings into any candidate."""
    if args[0] == "cp":
        # Limit the writing client before any archive data reaches temporary storage.
        require(type(cap) is int and cap > 0)
        return subprocess.run(["prlimit", f"--fsize={cap}:{cap}", "--", *images.DOCKER, *args],
                              check=True, timeout=LIMIT, stderr=subprocess.DEVNULL, **options)
    if args[0] == "create":
        with TemporaryDirectory() as clean:
            return subprocess.run([*images.DOCKER, *args], check=True, timeout=LIMIT, stderr=subprocess.DEVNULL,
                                  env={**os.environ, "DOCKER_CONFIG": clean}, **options)
    return subprocess.run([*images.DOCKER, *args], check=True, timeout=LIMIT, stderr=subprocess.DEVNULL, **options)


def inspect_role(folder, role, receipt):
    """A never-started container exposes the filesystem without executing candidate code."""
    image = receipt["images"][role]
    info, = json.loads(command("image", "inspect", image, stdout=subprocess.PIPE).stdout)
    check_config(info, role, receipt)
    created = command("create", "--pull=never", "--network=none", "--read-only", image, stdout=subprocess.PIPE)
    container = created.stdout.decode("ascii").strip()
    require(re.fullmatch("[0-9a-f]{64}", container))
    try:
        with TemporaryFile() as archive:
            command("cp", "--archive", container + ":/app", "-", stdout=archive, cap=MAX_APP_ARCHIVE)
            archive.seek(0)
            check_archive(archive, folder)
        return system.verify(command, container, PIN)
    finally:
        command("rm", "-v", container, stdout=subprocess.DEVNULL)


def verify(root, revision, digest, receipt):
    """Require the trusted source and full release identity before invoking the local Docker engine."""
    require(not any(os.environ.get(name) for name in ("DOCKER_HOST", "BUILDKIT_HOST")))
    manifest.verify(root, revision, digest)
    require(set(receipt) == {"revision", "digest", "images"})
    require(receipt["revision"] == revision and receipt["digest"] == digest)
    ids = receipt["images"]
    require(set(ids) == set(HOSTS) and len(set(ids.values())) == len(HOSTS))
    require(all(re.fullmatch("sha256:[0-9a-f]{64}", image) for image in ids.values()))
    common = None
    for role in HOSTS:
        observed = inspect_role(root / role, role, receipt)
        require(observed and (common is None or common == observed))
        common = observed
    return {"schema": 1, "revision": revision, "release": digest, "images": ids,
            "base": PIN["base"], "platform": PIN["platform"], "system": common}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    verify(args.directory, args.revision, args.digest, read(args.receipt))
    print("Verified five local runtime images.")
