"""Verify the isolated migration producer's native NuGet audit before its build can run."""
import json
from datetime import date, datetime, timezone
from pathlib import Path

START = date(2026, 12, 10)
EXPIRY = date(2027, 1, 9)
IDENTITY = "https://github.com/advisories/GHSA-47j5-f64q-w7xc"
NORMALIZATION = "https://github.com/advisories/GHSA-fq9x-gv3c-8fxr"
CRYPTOGRAPHY = "https://github.com/advisories/GHSA-jhxf-6qff-p2jg"
APPROVED = (
    ("Microsoft.AspNetCore.Identity.EntityFrameworkCore", "10.0.12", "NU1902", "moderate", IDENTITY, START),
    ("Microsoft.Extensions.Identity.Core", "10.0.12", "NU1902", "moderate", IDENTITY, START),
    ("Microsoft.Extensions.Identity.Core", "10.0.12", "NU1903", "high", NORMALIZATION, date(2026, 12, 12)),
    ("Microsoft.Bcl.Cryptography", "10.0.2", "NU1903", "high", CRYPTOGRAPHY, START),
)


def review_assets(assets, today):
    """Match each audit diagnostic against the resolved library and complete approved native message."""
    if not isinstance(assets, dict):
        raise ValueError("Missing NuGet audit assets")
    libraries = assets.get("libraries")
    logs = assets.get("logs", [])
    if not isinstance(libraries, dict) or not isinstance(logs, list):
        raise ValueError("Missing or malformed NuGet audit assets")
    findings = []
    for log in logs:
        if not isinstance(log, dict) or not isinstance(log.get("code"), str) or not log["code"].strip():
            raise ValueError("Malformed NuGet restore diagnostic")
        if not log["code"].startswith("NU19"):
            continue
        for name, version, code, severity, url, approved_from in APPROVED:
            library = libraries.get(f"{name}/{version}", {})
            message = f"Package '{name}' {version} has a known {severity} severity vulnerability, {url}"
            if (approved_from <= today < EXPIRY and isinstance(library, dict) and library.get("type") == "package"
                    and log["code"] == code and log.get("level") == "Warning"
                    and log.get("libraryId") == name and log.get("message") == message):
                findings.append({"package": name, "version": version, "severity": severity, "advisory": url})
                break
        else:
            raise ValueError(f"Unapproved frozen producer audit diagnostic: {log['code']} {log.get('message')}")
    return findings


def verify_restore(project, checkout, evidence):
    """Check assets for every member of this exact restore graph and retain its reviewed findings."""
    graph_file = project.parent / "obj" / f"{project.name}.nuget.dgspec.json"
    graph = json.loads(graph_file.read_text())
    if set(graph["restore"]) != {str(project)} or project.as_posix() not in graph["projects"] or len(graph["projects"]) < 2:
        raise ValueError("Incomplete frozen producer restore graph")
    now = datetime.now(timezone.utc)
    projects = {}
    for name, spec in graph["projects"].items():
        path = Path(name)
        if path != project and not path.is_relative_to(checkout):
            raise ValueError("Unexpected project in frozen producer restore")
        assets = json.loads((Path(spec["restore"]["outputPath"]) / "project.assets.json").read_text())
        restore = assets["project"]["restore"]
        if (restore["projectPath"] != name or restore["restoreAuditProperties"] !=
                {"enableAudit": "true", "auditLevel": "low", "auditMode": "all"}
                or not restore["warningProperties"]["allWarningsAsErrors"]):
            raise ValueError("Frozen producer restore did not run its required audit")
        key = project.name if path == project else path.relative_to(checkout).as_posix()
        projects[key] = review_assets(assets, now.date())
    evidence.mkdir(parents=True, exist_ok=True)
    (evidence / "baseline-audit.json").write_text(json.dumps({
        "checkedAt": now.isoformat(), "exceptionExpires": EXPIRY.isoformat(), "projects": projects,
    }, indent=2) + "\n")
