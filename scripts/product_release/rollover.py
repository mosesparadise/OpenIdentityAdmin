"""Check loaded issuer keys across cold starts without activating issuance."""
from contextlib import contextmanager
from dataclasses import dataclass, replace
import hashlib
import os
from pathlib import Path
import secrets
import shutil
import subprocess
from tempfile import TemporaryDirectory
from time import monotonic, sleep, time

from . import replacement
from .contents import HOSTS, read, require

ISSUER = "https://issuer.release.invalid/"
DENIAL = b"Invalid issuer protection configuration or key ring. Check the issuer protection runbook."
PURPOSES = ("Signing", "Encryption", "Wrapping")
PREFIX = "Identity__Protection__"
REPORT = "issuer-inventory-v1.json"


@dataclass(frozen=True, repr=False)
class Credential:
    path: Path
    password: str
    certificate: str
    key: str


def openssl(*args, data=b""):
    result = subprocess.run(["openssl", *args], input=data, env={"PATH": os.environ["PATH"]},
                            capture_output=True, timeout=60, umask=0o077, check=False)
    require(result.returncode == 0)
    return result.stdout


def fingerprint(data):
    return hashlib.sha256(data).hexdigest().upper()


def generate(directory, purpose, generation):
    """Only encrypted files. Supply passwords through pipes, never command arguments."""
    password = secrets.token_urlsafe(32)
    line = (password + "\n").encode("ascii")
    usage = "digitalSignature" if purpose == "Signing" else "keyEncipherment"
    target = directory / f"{purpose}-{generation}.pfx"
    with TemporaryDirectory(dir=directory) as scratch:
        key, certificate = Path(scratch) / "key", Path(scratch) / "certificate"
        openssl("req", "-x509", "-newkey", "rsa:3072", "-sha256", "-days", "2", "-subj", "/CN=release.invalid",
                "-addext", "keyUsage=critical," + usage, "-keyout", key, "-out", certificate,
                "-passout", "stdin", data=line)
        openssl("pkcs12", "-export", "-inkey", key, "-in", certificate, "-out", target,
                "-passin", "stdin", "-passout", "stdin", data=line * 2)
        require(target.stat().st_mode & 0o777 == 0o600)
        der = openssl("x509", "-in", certificate, "-outform", "DER")
        public = openssl("x509", "-in", certificate, "-pubkey", "-noout")
        spki = openssl("pkey", "-pubin", "-outform", "DER", data=public)
        return Credential(target, password, fingerprint(der), fingerprint(spki))


def slots(old, new):
    """Keep the original wrapper even after removing both retired token keys."""
    initial = {(purpose, "Active"): old[purpose] for purpose in PURPOSES}
    staged = {**initial, **{(purpose, "Staged"): new[purpose] for purpose in ("Signing", "Encryption")}}
    active = {(purpose, "Active"): new[purpose] for purpose in PURPOSES}
    retained = {**active, **{(purpose, "Retiring"): old[purpose] for purpose in PURPOSES}}
    retired = {**active, ("Wrapping", "Retiring"): old["Wrapping"]}
    return initial, staged, retained, retired


def configuration(ring, report, keys):
    config = {"Identity__Issuer": ISSUER, "Identity__KeyInventory__Directory": str(report),
              PREFIX + "DataProtection__KeyRingPath": str(ring)}
    for (purpose, role), credential in keys.items():
        group = "DataProtection" if purpose == "Wrapping" else purpose
        suffix = {"Active": "__Current" if purpose == "Wrapping" else "",
                  "Staged": "__Staged", "Retiring": "__Previous__0"}[role]
        name = PREFIX + group + suffix
        config[name + "__Path"] = str(credential.path)
        config[name + "__Password"] = credential.password
    return config


def verify(report, keys, started, now):
    require(set(report) == {"version", "issuer", "capturedAt", "items"})
    require(report["issuer"] == ISSUER and type(report["version"]) is int and report["version"] == 1)
    require(type(report["capturedAt"]) is int and started <= report["capturedAt"] <= now)
    pending = dict(keys)
    for item in report["items"]:
        require(set(item) == {"purpose", "role", "certificateSha256", "keySha256", "notBefore", "notAfter"})
        expected = pending.pop((item["purpose"], item["role"]), None)
        require(expected and (item["certificateSha256"], item["keySha256"]) == (expected.certificate, expected.key))
        require(type(item["notBefore"]) is int and type(item["notAfter"]) is int)
        require(item["notBefore"] <= report["capturedAt"] < item["notAfter"])
    require(not pending)


def observe(root, login, ring, keys):
    with TemporaryDirectory() as directory:
        report = Path(directory) / REPORT
        started = int(time())
        with replacement.running(root, "issuer", login, protection=configuration(ring, directory, keys)) as issuer:
            issuer.probe("/.well-known/openid-configuration", 404, b"")
            issuer.probe("/account/administrator/login", 404, b"")
            while not report.exists() and monotonic() < issuer.deadline:
                sleep(0.1)
            require(report.is_file() and not report.is_symlink() and report.stat().st_size <= 16384)
            require(report.stat().st_mode & 0o777 == 0o600)
            verify(read(report), keys, started, int(time()))
            issuer.check(True)


def reject_missing(root, login, ring, retired):
    keys = dict(retired)
    del keys["Wrapping", "Retiring"]
    with TemporaryDirectory() as home, TemporaryDirectory() as directory:
        env = replacement.settings("issuer", login, home)
        env.update(configuration(ring, directory, keys))
        result = subprocess.run(["dotnet", HOSTS["issuer"] + ".dll"], cwd=root / "issuer", env=env,
                                capture_output=True, timeout=60, check=False, umask=0o077)
        require(result.returncode == 2 and result.stderr.strip() == DENIAL and not result.stdout.strip())
        require(not any(Path(directory).iterdir()))


def snapshot(directory):
    files = {}
    for path in directory.iterdir():
        require(not path.is_symlink() and path.is_file() and path.stat().st_size > 0)
        files[path.name] = fingerprint(path.read_bytes())
    require(files)
    return files


def restore_dependencies(root, login, backup, retired, original, credentials):
    """Rebind only file locations. Retain the original issuer, slots and out-of-band passwords."""
    with TemporaryDirectory() as temporary:
        work = Path(temporary)
        vault, ring = work / "vault", work / "ring"
        require(snapshot(backup / "vault") == credentials and snapshot(backup / "ring") == original)
        shutil.copytree(backup / "vault", vault)
        shutil.copytree(backup / "ring", ring)
        copied = {slot: replace(key, path=vault / key.path.name) for slot, key in retired.items()}
        require(snapshot(vault) == credentials and snapshot(ring) == original)
        observe(root, login, ring, copied)
        require(snapshot(vault) == credentials and snapshot(ring) == original)


@contextmanager
def prepared(root, login):
    with TemporaryDirectory() as temporary:
        base = Path(temporary)
        vault, ring, restored = base / "vault", base / "ring", base / "restored"
        vault.mkdir(mode=0o700)
        ring.mkdir(mode=0o700)
        generations = [{purpose: generate(vault, purpose, index) for purpose in PURPOSES} for index in range(2)]
        require(len({key.key for generation in generations for key in generation.values()}) == 6)
        credentials = snapshot(vault)
        initial, staged, retained, retired = slots(*generations)
        observe(root, login, ring, initial)
        original = snapshot(ring)
        require(any(name.startswith("key-") and name.endswith(".xml") for name in original))
        for keys in (staged, retained, retired):
            observe(root, login, ring, keys)
            require(snapshot(ring) == original)
        shutil.copytree(ring, restored)
        require(snapshot(restored) == original)
        reject_missing(root, login, restored, retired)
        require(snapshot(restored) == original and snapshot(vault) == credentials)
        observe(root, login, restored, retired)
        require(snapshot(restored) == original and snapshot(vault) == credentials)

        def capture():
            backup = base / "backup"
            backup.mkdir(mode=0o700)
            shutil.copytree(vault, backup / "vault")
            shutil.copytree(ring, backup / "ring")
            return lambda: restore_dependencies(root, login, backup, retired, original, credentials)

        yield capture
