"""Offline bounds for the reviewed M09-C machine workload. Never starts a service or sends requests."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]
HOST = Path("src/backend/IdentityPlatform.AuthServer/Features")
STORAGE = Path("src/persistence/IdentityPlatform.Infrastructure/Features/Identity/ManagedApplications")
POLICY = HOST / "Accounts/Shared/AccountPolicy.cs"
LIMITS = STORAGE / "ManagedLoginRules.cs"
REVIEWED = (
    POLICY, HOST / "Accounts/Shared/AccountProtection.cs", HOST / "Accounts/Setup.cs", HOST / "Setup.cs",
    HOST / "Protocol/Hosting/ProtocolOptions.cs", HOST / "Protocol/Token/Setup.cs",
    HOST / "Protocol/ManagedApplications/ManagedIssuanceCoordinator.cs",
    HOST / "Protocol/ManagedApplications/MachineIssuance.cs", LIMITS, STORAGE / "ManagedNativeBudget.cs",
)
# Bind the arithmetic to the reviewed admission, grant and storage semantics, including their wiring.
REVIEW_DIGEST = "c2938bf12e419f0041318638e2543bed57777e10d2fa491e2af7c609694d60ca"
INSTANCES = 2
MINUTES = 30
READ_RATE = 20
EXCHANGE_RATE = 50
SECONDS = 60 * MINUTES


def reviewed_sources(root):
    digest = sha256()
    sources = {}
    for path in REVIEWED:
        source = (root / path).read_text(encoding="utf-8")
        digest.update(path.as_posix().encode() + b"\0" + source.encode() + b"\0")
        sources[path] = source
    if digest.hexdigest() != REVIEW_DIGEST:
        raise ValueError("Issuer admission or retention sources require capacity review")
    return sources


def constant(source, name):
    match, = re.findall(rf"^    internal const int {name} = ([1-9][0-9_]*);$", source, re.MULTILINE)
    return int(match)


def minimum_successes(offers):
    """Unexpected failures must be strictly below one per thousand, without rounding."""
    if type(offers) is not int or offers < 1:
        raise ValueError("Positive integer offer count required")
    return offers - (offers - 1) // 1000


def evaluate(occupied, authorizations, *, root=ROOT):
    """Model uninterrupted processes and no reclamation. Occupancy is global across managed clients."""
    if any(type(count) is not int or count < 0 for count in (occupied, authorizations)):
        raise ValueError("Nonnegative integer occupancy required")
    sources = reviewed_sources(root)
    permits = constant(sources[POLICY], "RequestsPerMinute")
    capacity = constant(sources[LIMITS], "TokenLimit")
    grant_capacity = constant(sources[LIMITS], "AuthorizationLimit")
    # A half-open interval can span a partial window at each end.
    admissions = INSTANCES * (MINUTES + 1) * permits
    remaining = max(0, capacity - occupied) if authorizations <= grant_capacity else 0
    needed = minimum_successes(SECONDS * EXCHANGE_RATE)
    ceiling = min(admissions, remaining)
    return {
        "model": "no-reclamation",
        "status": "blocked" if ceiling < needed else "measurement-required",
        "read_offers": SECONDS * READ_RATE, "read_successes_required": minimum_successes(SECONDS * READ_RATE),
        "exchange_offers": SECONDS * EXCHANGE_RATE, "exchange_successes_required": needed,
        "protected_per_minute": INSTANCES * permits, "in_window_upper_bound": admissions,
        "managed_tokens": occupied, "managed_authorizations": authorizations,
        "token_limit": capacity, "authorization_limit": grant_capacity, "retained_headroom": remaining,
        "in_window_success_upper_bound": ceiling,
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--managed-tokens", required=True, type=int)
    parser.add_argument("--managed-authorizations", required=True, type=int)
    options = parser.parse_args()
    try:
        report = evaluate(options.managed_tokens, options.managed_authorizations)
    except (OSError, ValueError):
        parser.exit(2, "Capacity inputs unavailable or outside the reviewed contract.\n")
    print(json.dumps(report, sort_keys=True))
    raise SystemExit(1 if report["status"] == "blocked" else 0)
