"""Rehearse the private, restricted container profile without activating application services."""
import argparse
from contextlib import contextmanager
import json
from pathlib import Path
import re
import subprocess

from . import inspect_images
from .contents import read, require
from .images import USER
from .inspect_images import command

TEMP = "rw,noexec,nosuid,nodev,size=64m,mode=0700,uid=1654,gid=1654"
ISOLATION = ["--pull=never", "--network=none", "--read-only", "--user=" + USER, "--cap-drop=ALL",
             "--security-opt=no-new-privileges=true", "--ipc=none", "--pids-limit=256",
             "--log-driver=none", "--ulimit=core=0:0", "--tmpfs=/tmp:" + TEMP,
             "--env=HOME=/tmp", "--env=TMPDIR=/tmp", "--env=DOTNET_EnableDiagnostics=0"]
PROBE = r"""
set -eu
test "$(id -u):$(id -g)" = "1654:1654"
grep -Eq '^NoNewPrivs:[[:space:]]+1$' /proc/self/status
grep -Eq '^Seccomp:[[:space:]]+2$' /proc/self/status
for capability in CapEff CapPrm CapBnd; do
    grep -Eq "^$capability:[[:space:]]+0+$" /proc/self/status
done
awk '$5=="/" && $6 ~ /(^|,)ro(,|$)/ {found=1} END {exit !found}' /proc/self/mountinfo
awk '$5=="/tmp" && / - tmpfs / && $6 ~ /nosuid/ && $6 ~ /nodev/ && $6 ~ /noexec/ {found=1} END {exit !found}' /proc/self/mountinfo
test "$(stat -c "%u:%g:%a" /tmp)" = "1654:1654:700"
test ! -e /tmp/attempt
echo private > /tmp/attempt
test "$(cat /tmp/attempt)" = private
test -r /app/appsettings.json
test ! -w /app
dotnet --list-runtimes > /tmp/frameworks
grep -q '^Microsoft.AspNetCore.App 10\.0\.16 ' /tmp/frameworks
"""


def check_policy(info, image):
    """Check the effective Docker configuration before any candidate process runs."""
    host = info["HostConfig"]
    require(info["Image"] == image and info["Config"]["User"] == USER)
    require(host["ReadonlyRootfs"] is True and host["Privileged"] is False)
    require(host["NetworkMode"] == host["IpcMode"] == "none" and host["PidsLimit"] == 256)
    require(host["LogConfig"]["Type"] == "none" and host["Tmpfs"] == {"/tmp": TEMP})
    require(host["CapDrop"] == ["ALL"] and host["SecurityOpt"] == ["no-new-privileges=true"])
    require(not any(host.get(key) for key in ("Binds", "Mounts", "VolumesFrom", "Devices", "CapAdd",
                                             "PortBindings", "PublishAllPorts", "PidMode", "UTSMode")))
    require(not info["Config"].get("Volumes"))
    require({"Name": "core", "Hard": 0, "Soft": 0} in host["Ulimits"])


@contextmanager
def isolated(image, *, environment=None):
    """Create a probe or role by immutable ID and remove only the owned container even on timeout."""
    require(re.fullmatch("sha256:[0-9a-f]{64}", image))
    if environment is None:
        args = ["--entrypoint=/bin/sh", image, "-c", PROBE]
    else:
        args = [*["--env=" + value for value in environment], image]
    created = command("create", *ISOLATION, *args, stdout=subprocess.PIPE)
    container = created.stdout.decode("ascii").strip()
    require(re.fullmatch("[0-9a-f]{64}", container))
    try:
        info, = json.loads(command("container", "inspect", container, stdout=subprocess.PIPE).stdout)
        check_policy(info, image)
        yield container, info
    finally:
        command("rm", "-fv", container, stdout=subprocess.DEVNULL)


def rehearse(receipt):
    """Start twice to prove writable scratch data does not survive a stop."""
    for image in receipt["images"].values():
        with isolated(image) as (container, _):
            for _ in range(2):
                command("start", container, stdout=subprocess.DEVNULL)
                status = command("wait", container, stdout=subprocess.PIPE)
                require(status.stdout.strip() == b"0")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--revision", required=True)
    parser.add_argument("--digest", required=True)
    args = parser.parse_args()
    candidate = read(args.receipt)
    inspect_images.verify(args.directory, args.revision, args.digest, candidate)
    rehearse(candidate)
    print("Verified restricted execution and ephemeral storage for all five images.")
