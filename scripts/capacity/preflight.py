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
WINDOW = HOST / "Accounts/Shared/IssuerAdmissionWindow.cs"
TRANSPORT = STORAGE.parent.parent / "ProtocolTransport"
LIMITS = STORAGE / "ManagedLoginRules.cs"
SCHEDULE = Path("tests/shared/Capacity/CapacitySchedule.cs")
REVIEWED = (
    SCHEDULE,
    Path("src/core/IdentityPlatform.Core/Features/Applications/MachineClientRules.cs"),
    STORAGE.parent.parent / "Applications/ApplicationPolicyModel.cs",
    POLICY, WINDOW, HOST / "Accounts/Shared/AccountProtection.cs", HOST / "Accounts/Setup.cs", HOST / "Setup.cs",
    HOST / "Protocol/Hosting/ProtocolOptions.cs", HOST / "Protocol/Token/Setup.cs",
    HOST / "Protocol/Hosting/Setup.cs", HOST / "Protocol/Hosting/ProtocolHosting.cs",
    HOST / "Protocol/ManagedApplications/ManagedTokenAdmission.cs",
    HOST / "Protocol/ManagedApplications/ManagedIssuanceCoordinator.cs",
    TRANSPORT / "ProtocolHttpBoundary.cs", TRANSPORT / "ProtocolResponseTransfer.cs",
    TRANSPORT / "ProtocolResponseDeadline.cs", TRANSPORT / "ProtocolResponseChild.cs",
    STORAGE.parent.parent / "ProtocolStorage/ProtocolStorageRequest.cs",
    HOST / "Protocol/ManagedApplications/MachineIssuance.cs", LIMITS, STORAGE / "ManagedNativeBudget.cs",
)
# Bind the arithmetic to the reviewed admission, grant and storage semantics, including their wiring.
REVIEW_DIGEST = "c80814878a9dd1b71898a6ffab03abe955a242d165511edec0b062f4568b9531"
INSTANCES = 2
MINUTES = 30
READ_RATE = 20
EXCHANGE_RATE = 50
MINUTE = 60
SECONDS = MINUTE * MINUTES
MAX_WARMUP = 300
NO_COMPETITION = (0, 0)
BALANCED = 50
PERCENT = 100
SECOND_MS = 1_000
MINUTE_MS = MINUTE * SECOND_MS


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


def peer_budget(attempts, permits, competing_attempts, competing_machines, committed_attempts):
    """Reserve competing work first in every intersecting minute. Never lend permits across peers."""
    if committed_attempts > competing_attempts:
        raise ValueError("Committed attempts must be a subset of uncredited attempts")
    charges = max(0, attempts - competing_attempts)
    available = max(0, permits - competing_attempts - competing_machines) if charges else 0
    return {
        "competing_attempts": competing_attempts, "competing_machines": competing_machines,
        "committed_attempts": committed_attempts,
        "uncredited_slots_left": charges, "exchange_permits_left": available,
        "warmup_offers": 0, "warmup_admitted": 0, "exchange_offers": 0, "scheduled_admitted": 0,
    }


def apply_schedule(peers, warmup, first_percent, window_age_ms):
    """Spend permits on exact due times. Only a request at or after expiry opens the next window."""
    if type(first_percent) is not int or not 0 <= first_percent <= PERCENT:
        raise ValueError("Expected a whole percentage")
    if (type(window_age_ms) not in (list, tuple) or len(window_age_ms) != INSTANCES or
            any(type(age) is not int or not 0 <= age < MINUTE_MS for age in window_age_ms)):
        raise ValueError("Expected the initial age of each fixed window in milliseconds")
    opened = [-age for age in window_age_ms]
    remaining = [peer["exchange_permits_left"] for peer in peers]
    # Phase ordinals reset, but warm-up and measurement share a continuous clock and reservations.
    for start, seconds, offered, admitted in ((0, warmup, "warmup_offers", "warmup_admitted"),
                                             (warmup, SECONDS, "exchange_offers", "scheduled_admitted")):
        for ordinal in range(seconds * EXCHANGE_RATE):
            # Route to the first peer exactly when the rounded-up share of this prefix increases.
            node = 0 if (-ordinal * first_percent) % PERCENT < first_percent else 1
            due = start * SECOND_MS + ordinal * SECOND_MS // EXCHANGE_RATE
            peer = peers[node]
            if due - opened[node] >= MINUTE_MS:
                opened[node] = due
                remaining[node] = peer["exchange_permits_left"]
            peer[offered] += 1
            if remaining[node]:
                remaining[node] -= 1
                peer[admitted] += 1
    for peer in peers:
        peer["exchange_upper_bound"] = min(peer["exchange_offers"], (MINUTES + 1) * peer["exchange_permits_left"])


def evaluate(occupied, authorizations, machine, *, warmup_seconds=MAX_WARMUP,
             competing_attempts=NO_COMPETITION, competing_machines=NO_COMPETITION,
             committed_attempts=NO_COMPETITION, first_percent=BALANCED, window_age_ms=(0, 0), root=ROOT):
    """Count pre-warm-up history and reserve one native row per planned warm-up or competing issuance."""
    if type(warmup_seconds) is not int or not 1 <= warmup_seconds <= MAX_WARMUP:
        raise ValueError("Reference warm-up outside the reviewed schedule")
    for counts in competing_attempts, competing_machines, committed_attempts:
        if type(counts) not in (tuple, list) or len(counts) != INSTANCES or any(type(n) is not int or n < 0 for n in counts):
            raise ValueError("Expected nonnegative whole counts for each issuer")
    if any(type(count) is not int or count < 0 for count in (occupied, authorizations, machine)):
        raise ValueError("Nonnegative integer occupancy required")
    if machine > occupied:
        raise ValueError("Machine tokens must be included in the total")
    other = occupied - machine
    sources = reviewed_sources(root)
    attempts = constant(sources[POLICY], "RequestsPerMinute")
    permits = constant(sources[WINDOW], "TotalPerMinute")
    capacity = constant(sources[LIMITS], "TokenLimit")
    machine_capacity = constant(sources[LIMITS], "MachineTokenLimit")
    grant_capacity = constant(sources[LIMITS], "AuthorizationLimit")
    # A half-open interval can span a partial window at each end.
    admissions = INSTANCES * (MINUTES + 1) * permits
    peers = [peer_budget(attempts, permits, charged, issued, lost)
             for charged, issued, lost in zip(competing_attempts, competing_machines, committed_attempts, strict=True)]
    apply_schedule(peers, warmup_seconds, first_percent, window_age_ms)
    # Budget shared storage across the continuous run. Do not count a shared phase boundary twice.
    windows = (SECONDS + warmup_seconds + MINUTE - 1) // MINUTE + 1
    competing = windows * (sum(competing_machines) + sum(committed_attempts))
    warmup = warmup_seconds * EXCHANGE_RATE
    eligible = other <= capacity and authorizations <= grant_capacity
    remaining = max(0, machine_capacity - machine) if eligible else 0
    needed = minimum_successes(SECONDS * EXCHANGE_RATE)
    headroom = max(0, remaining - warmup - competing)
    ceiling = min(headroom, sum(peer["exchange_upper_bound"] for peer in peers))
    scheduled = sum(peer["scheduled_admitted"] for peer in peers)
    return {
        "model": "no-reclamation",
        "first_peer_percent": first_percent, "initial_window_age_ms": list(window_age_ms),
        "scheduled_exchange_admissions": scheduled, "scheduled_denials": SECONDS * EXCHANGE_RATE - scheduled,
        "scheduled_success_upper_bound": min(ceiling, scheduled),
        "warmup_seconds": warmup_seconds, "warmup_machine_reservation": warmup,
        "warmup_read_offers": warmup_seconds * READ_RATE, "run_window_limit_per_issuer": windows,
        "competing_machine_reservation": competing, "measurement_headroom": headroom, "issuers": peers,
        "status": "blocked" if min(ceiling, scheduled) < needed else "measurement-required",
        "read_offers": SECONDS * READ_RATE, "read_successes_required": minimum_successes(SECONDS * READ_RATE),
        "exchange_offers": SECONDS * EXCHANGE_RATE, "exchange_successes_required": needed,
        "uncredited_per_minute_per_issuer": attempts, "protected_per_minute_per_issuer": permits,
        "protected_per_minute": INSTANCES * permits, "in_window_upper_bound": admissions,
        "managed_tokens": occupied, "managed_authorizations": authorizations,
        "machine_tokens": machine, "machine_token_limit": machine_capacity,
        "other_managed_tokens": other, "other_token_limit": capacity,
        "authorization_limit": grant_capacity, "retained_headroom": remaining,
        "in_window_success_upper_bound": ceiling,
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--managed-tokens", required=True, type=int, help="All pre-warm-up managed tokens including machine access tokens")
    parser.add_argument("--machine-tokens", required=True, type=int, help="Machine access subset of the managed total")
    parser.add_argument("--managed-authorizations", required=True, type=int)
    parser.add_argument("--warmup-seconds", type=int, default=MAX_WARMUP, help="Whole seconds before measurement (1 to 300, default 300)")
    parser.add_argument("--competing-attempts", type=int, nargs=INSTANCES, default=NO_COMPETITION,
                        metavar=("FIRST", "SECOND"), help="Other uncredited attempts per minute on each peer")
    parser.add_argument("--competing-machines", type=int, nargs=INSTANCES, default=NO_COMPETITION,
                        metavar=("FIRST", "SECOND"), help="Other published machine exchanges per minute on each peer")
    parser.add_argument("--committed-attempts", type=int, nargs=INSTANCES, default=NO_COMPETITION,
                        metavar=("FIRST", "SECOND"), help="Subset of competing attempts retaining machine tokens per minute")
    parser.add_argument("--first-peer-percent", type=int, default=BALANCED, help="Evenly spread first-peer share from 0 to 100")
    parser.add_argument("--window-age-ms", type=int, nargs=INSTANCES, default=(0, 0),
                        metavar=("FIRST", "SECOND"), help="Age of each admission window at warm-up start from 0 to 59999 ms")
    options = parser.parse_args()
    try:
        report = evaluate(options.managed_tokens, options.managed_authorizations, options.machine_tokens,
                          warmup_seconds=options.warmup_seconds, competing_attempts=options.competing_attempts,
                          competing_machines=options.competing_machines,
                          committed_attempts=options.committed_attempts, first_percent=options.first_peer_percent,
                          window_age_ms=options.window_age_ms)
    except (OSError, ValueError):
        parser.exit(2, "Capacity inputs unavailable or outside the reviewed contract.\n")
    print(json.dumps(report, sort_keys=True))
    raise SystemExit(1 if report["status"] == "blocked" else 0)
