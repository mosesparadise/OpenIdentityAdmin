"""Verify the isolated migration producer's native NuGet audit before its build can run."""
import json
from datetime import datetime, timezone
from pathlib import Path


def review_assets(assets):
    """The serviced producer has no warning allowance, even for previously approved advisories."""
    if not isinstance(assets, dict) or not isinstance(assets.get("libraries"), dict):
        raise ValueError("Missing or malformed NuGet audit assets")
    if assets.get("logs", []) != []:
        raise ValueError("Serviced producer restore diagnostics must be empty")
    return []


def verify_restore(project, checkout, evidence, build, servicing):
    """Check assets for every member of this exact restore graph and retain its reviewed findings."""
    graph_file = build / "obj" / project.stem / f"{project.name}.nuget.dgspec.json"
    graph = json.loads(graph_file.read_text())
    if set(graph["restore"]) != {str(project)} or str(project) not in graph["projects"] or len(graph["projects"]) < 2:
        raise ValueError("Incomplete frozen producer restore graph")
    now = datetime.now(timezone.utc)
    projects = {}
    for name, spec in graph["projects"].items():
        path = Path(name)
        if path != project and not path.is_relative_to(checkout):
            raise ValueError("Unexpected project in frozen producer restore")
        assets = json.loads((Path(spec["restore"]["outputPath"]) / "project.assets.json").read_text())
        restore = assets["project"]["restore"]
        if (restore["projectPath"] != name or restore["restoreLockProperties"] != {
                "restorePackagesWithLockFile": "true", "restoreLockedMode": True,
                "nuGetLockFilePath": str(servicing / (path.stem + ".lock.json"))}
                or restore["restoreAuditProperties"] !=
                {"enableAudit": "true", "auditLevel": "low", "auditMode": "all"}
                or not restore["warningProperties"]["allWarningsAsErrors"]):
            raise ValueError("Frozen producer restore did not run its required audit")
        key = project.name if path == project else path.relative_to(checkout).as_posix()
        projects[key] = review_assets(assets)
    evidence.mkdir(parents=True, exist_ok=True)
    (evidence / "baseline-audit.json").write_text(json.dumps({
        "checkedAt": now.isoformat(), "projects": projects,
    }, indent=2) + "\n")
