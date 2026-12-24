"""Bind a closed release directory to a committed source and an independently retained digest."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import stat

from .contents import HOSTS, REPORT, require


def regular(path):
    info = path.lstat()
    require(stat.S_ISREG(info.st_mode) and info.st_nlink == 1)
    return info


def file_digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def entries(root, directory):
    """Enumerate the actual tree, including empty directories, without following links."""
    for path in sorted(directory.iterdir()):
        if directory == root and path.name == REPORT:
            continue
        name = path.relative_to(root).as_posix()
        if stat.S_ISDIR(path.lstat().st_mode):
            yield {"directory": name}
            yield from entries(root, path)
        else:
            info = regular(path)
            yield {"file": name, "bytes": info.st_size, "sha256": file_digest(path)}


def render(root, revision):
    require(re.fullmatch("[0-9a-f]{40}", revision))
    require(stat.S_ISDIR(root.lstat().st_mode))
    require({p.name for p in root.iterdir()} - {REPORT} == set(HOSTS))
    for role, name in HOSTS.items():
        require(stat.S_ISDIR((root / role).lstat().st_mode))
        require(regular(root / role / (name + ".dll")).st_size > 0)
    manifest = {"format": 1, "revision": revision, "entries": list(entries(root, root))}
    return (json.dumps(manifest, sort_keys=True, separators=(",", ":")) + "\n").encode("ascii")


def create(root, revision):
    report = render(root, revision)
    with (root / REPORT).open("xb") as stream:
        stream.write(report)
    return hashlib.sha256(report).hexdigest()


def verify(root, revision, digest):
    """Reconstruct from disk without interpreting any paths supplied by the candidate."""
    require(re.fullmatch("[0-9a-f]{64}", digest))
    report = render(root, revision)
    require(hashlib.sha256(report).hexdigest() == digest)
    path = root / REPORT
    require(regular(path).st_size == len(report) and path.read_bytes() == report)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    try:
        verify(args.directory, args.revision, args.digest)
    except (OSError, ValueError):
        parser.exit(1, "Release verification failed.\n")
    print("Verified release contents and source revision.")
