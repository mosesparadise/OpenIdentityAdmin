import copy
from datetime import date
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
from check_supply_chain import require_no_vulnerabilities, inventory_licenses
from prepare_provider_baseline import require_frozen_packages
from frozen_producer_audit import review_assets


class FrozenProducerAdvisoryTests(unittest.TestCase):
    """Bind the temporary historical exception to exact native findings and its UTC lifetime."""

    def setUp(self):
        self.today = date(2026, 12, 12)
        self.findings = [
            ("Microsoft.AspNetCore.Identity.EntityFrameworkCore", "10.0.12", "NU1902", "moderate", "GHSA-47j5-f64q-w7xc"),
            ("Microsoft.Extensions.Identity.Core", "10.0.12", "NU1902", "moderate", "GHSA-47j5-f64q-w7xc"),
            ("Microsoft.Extensions.Identity.Core", "10.0.12", "NU1903", "high", "GHSA-fq9x-gv3c-8fxr"),
            ("Microsoft.Bcl.Cryptography", "10.0.2", "NU1903", "high", "GHSA-jhxf-6qff-p2jg"),
        ]
        self.assets = {"libraries": {}, "logs": []}
        for package, version, code, severity, advisory in self.findings:
            self.assets["libraries"][f"{package}/{version}"] = {"type": "package"}
            self.assets["logs"].append(self.warning(package, version, code, severity, advisory))

    @staticmethod
    def warning(package, version, code, severity, advisory):
        return {"code": code, "level": "Warning", "libraryId": package,
                "message": f"Package '{package}' {version} has a known {severity} severity vulnerability, "
                           f"https://github.com/advisories/{advisory}"}

    def test_exact_native_findings_are_retained_without_changing_input(self):
        original = copy.deepcopy(self.assets)
        for today in (self.today, date(2027, 1, 8)):
            with self.subTest(today=today):
                accepted = review_assets(self.assets, today)
                self.assertIsInstance(accepted, list)
                self.assertEqual(4, len(accepted))
        self.assertEqual(original, self.assets)

    def test_each_exact_finding_can_be_reviewed_without_requiring_removed_findings(self):
        for warning in self.assets["logs"]:
            with self.subTest(package=warning["libraryId"]):
                assets = {"libraries": self.assets["libraries"], "logs": [warning]}
                self.assertEqual(1, len(review_assets(assets, self.today)))

    def test_additional_identity_advisory_only_applies_from_approval_until_original_expiry(self):
        original = copy.deepcopy(self.assets)
        warning = original["logs"].pop(2)
        current = {"libraries": original["libraries"], "logs": [warning]}
        for day in (date(2026, 12, 10), date(2026, 12, 11)):
            self.assertEqual(3, len(review_assets(original, day)))
            with self.assertRaises(ValueError):
                review_assets(self.assets, day)
        for day in (date(2026, 12, 12), date(2027, 1, 8)):
            self.assertEqual([{"package": "Microsoft.Extensions.Identity.Core", "version": "10.0.12",
                               "severity": "high", "advisory": "https://github.com/advisories/GHSA-fq9x-gv3c-8fxr"}],
                             review_assets(current, day))
        with self.assertRaises(ValueError):
            review_assets(current, date(2027, 1, 9))

    def test_changed_package_version_advisory_and_severity_are_rejected(self):
        variants = [
            ("Microsoft.Extensions.Identity.Core", "10.0.13", "NU1903", "high", "GHSA-fq9x-gv3c-8fxr"),
            ("Microsoft.AspNetCore.Identity.EntityFrameworkCore", "10.0.12", "NU1903", "high", "GHSA-fq9x-gv3c-8fxr"),
            ("Microsoft.Extensions.Identity.Core", "10.0.12", "NU1902", "moderate", "GHSA-fq9x-gv3c-8fxr"),
            ("Microsoft.Extensions.Identity.Core", "10.0.12", "NU1903", "high", "GHSA-47j5-f64q-w7xc"),
            ("Unreviewed.Package", "10.0.2", "NU1903", "high", "GHSA-jhxf-6qff-p2jg"),
            ("Microsoft.Bcl.Cryptography", "10.0.14", "NU1903", "high", "GHSA-jhxf-6qff-p2jg"),
            ("Microsoft.Bcl.Cryptography", "10.0.2", "NU1903", "high", "GHSA-47j5-f64q-w7xc"),
            ("Microsoft.Bcl.Cryptography", "10.0.2", "NU1904", "critical", "GHSA-jhxf-6qff-p2jg"),
        ]
        for finding in variants:
            with self.subTest(finding=finding):
                package, version, *_ = finding
                assets = {"libraries": {f"{package}/{version}": {"type": "package"}},
                          "logs": [self.warning(*finding)]}
                with self.assertRaises(ValueError):
                    review_assets(assets, self.today)

    def test_warning_code_level_and_library_identity_must_match_message(self):
        for field, value in (("code", "NU1902"), ("level", "Error"),
                             ("libraryId", "Microsoft.Extensions.Identity.Core")):
            with self.subTest(field=field):
                assets = copy.deepcopy(self.assets)
                assets["logs"][-1][field] = value
                with self.assertRaises(ValueError):
                    review_assets(assets, self.today)

    def test_dependency_advisory_retrieval_failure_is_not_a_clean_result(self):
        assets = copy.deepcopy(self.assets)
        assets["logs"].append({"code": "NU1900", "level": "Warning",
                               "message": "Error occurred while getting package vulnerability data: source unavailable."})
        with self.assertRaises(ValueError):
            review_assets(assets, self.today)

    def test_missing_or_malformed_native_warning_fields_are_rejected(self):
        for field in ("code", "level", "libraryId", "message"):
            for value in (None, "", [], 1):
                with self.subTest(field=field, value=value):
                    assets = copy.deepcopy(self.assets)
                    assets["logs"][-1][field] = value
                    with self.assertRaises(ValueError):
                        review_assets(assets, self.today)
            with self.subTest(missing=field):
                assets = copy.deepcopy(self.assets)
                del assets["logs"][-1][field]
                with self.assertRaises(ValueError):
                    review_assets(assets, self.today)

    def test_malformed_assets_and_supplied_log_collections_are_rejected(self):
        cases = [None, [], {}, {"libraries": None}, {"libraries": []}]
        for logs in (None, {}, "warning", [None], ["warning"]):
            cases.append({"libraries": self.assets["libraries"], "logs": logs})
        for assets in cases:
            with self.subTest(assets=assets):
                with self.assertRaises(ValueError):
                    review_assets(assets, self.today)

    def test_advisory_message_must_be_complete_and_have_the_exact_public_url(self):
        message = self.assets["logs"][-1]["message"]
        variants = [message.replace("https://github.com/", "http://github.com/"),
                    message.replace("github.com/", "github.com.example/"),
                    message + " https://github.com/advisories/GHSA-47j5-f64q-w7xc",
                    message.replace("10.0.2", ""), "Known vulnerability"]
        for value in variants:
            with self.subTest(message=value):
                assets = copy.deepcopy(self.assets)
                assets["logs"][-1]["message"] = value
                with self.assertRaises(ValueError):
                    review_assets(assets, self.today)

    def test_warning_requires_the_exact_resolved_package_library(self):
        key = "Microsoft.Bcl.Cryptography/10.0.2"
        for replacement in (None, {"type": "project"}, {}, "package"):
            with self.subTest(library=replacement):
                assets = copy.deepcopy(self.assets)
                if replacement is None:
                    del assets["libraries"][key]
                else:
                    assets["libraries"][key] = replacement
                with self.assertRaises(ValueError):
                    review_assets(assets, self.today)

    def test_clean_native_assets_accept_absent_or_empty_logs_during_policy(self):
        for assets in ({"libraries": self.assets["libraries"]},
                       {"libraries": self.assets["libraries"], "logs": []},
                       {"libraries": {}}, {"libraries": {}, "logs": []}):
            self.assertEqual([], review_assets(assets, self.today))

    def test_affected_findings_are_rejected_before_policy_start_and_at_expiry(self):
        for today in (date(2026, 12, 9), date(2027, 1, 9), date(2027, 1, 10)):
            with self.subTest(today=today):
                with self.assertRaises(ValueError):
                    review_assets(self.assets, today)

    def test_clean_audit_remains_accepted_outside_exception_lifetime(self):
        for today in (date(2026, 12, 9), date(2027, 1, 9), date(2027, 1, 10)):
            for logs in (None, []):
                with self.subTest(today=today, logs=logs):
                    assets = {"libraries": self.assets["libraries"]}
                    if logs is not None:
                        assets["logs"] = logs
                    self.assertEqual([], review_assets(assets, today))


class FrozenProducerEvidenceTests(unittest.TestCase):
    """Keep upgrade candidates out of the historical producer's actual runtime package graph."""

    def setUp(self):
        self.lock = {"dependencies": {"net10.0": {
            "Microsoft.EntityFrameworkCore.Relational": {"type": "CentralTransitive", "resolved": "10.0.12"},
            "BuildOnly": {"type": "Transitive", "resolved": "1.0.0"}}}}

    def test_exact_frozen_runtime_subset_accepts_case_insensitive_package_ids(self):
        require_frozen_packages({"libraries": {
            "microsoft.entityframeworkcore.relational/10.0.12": {"type": "package"},
            "HistoricalProject/1.0.0": {"type": "project"}}}, self.lock)

    def test_upgrade_unknown_and_absent_runtime_packages_are_rejected(self):
        for name in ("Microsoft.EntityFrameworkCore.Relational/10.0.14", "Unknown/1.0.0", None):
            with self.subTest(name=name):
                libraries = {name: {"type": "package"}} if name else {}
                with self.assertRaisesRegex(ValueError, "frozen lock"):
                    require_frozen_packages({"libraries": libraries}, self.lock)


class AdvisoryEvidenceTests(unittest.TestCase):
    def setUp(self):
        self.path = str(Path("project.csproj").resolve())
        self.report = {"version": 1, "sources": ["https://api.nuget.org/v3/index.json"], "projects": [{"path": self.path}]}

    def test_complete_clean_inventory_passes(self):
        self.assertEqual(1, require_no_vulnerabilities(self.report, {self.path}))

    def test_missing_duplicate_and_lookup_errors_fail(self):
        for transform in (lambda r: r.update(projects=[]), lambda r: r["projects"].append(r["projects"][0]),
                          lambda r: r.update(problems=[{"text": "source unavailable"}]),
                          lambda r: r.update(sources=[])):
            with self.subTest(transform=transform):
                report = copy.deepcopy(self.report)
                transform(report)
                with self.assertRaises(ValueError):
                    require_no_vulnerabilities(report, {self.path})

    def test_top_level_and_transitive_vulnerabilities_fail(self):
        for group in ("topLevelPackages", "transitivePackages"):
            report = copy.deepcopy(self.report)
            report["projects"][0]["frameworks"] = [{group: [{"id": "synthetic", "resolvedVersion": "1.0.0", "vulnerabilities": [{"severity": "High"}]}]}]
            with self.assertRaisesRegex(ValueError, "Known vulnerability"):
                require_no_vulnerabilities(report, {self.path})

    def test_frozen_normalization_exception_does_not_apply_to_active_project(self):
        package = {"id": "Microsoft.Extensions.Identity.Core", "resolvedVersion": "10.0.12",
                   "vulnerabilities": [{"severity": "High", "advisoryurl": "https://github.com/advisories/GHSA-fq9x-gv3c-8fxr"}]}
        self.report["projects"][0]["frameworks"] = [{"transitivePackages": [package]}]
        with self.assertRaisesRegex(ValueError, "Known vulnerability"):
            require_no_vulnerabilities(self.report, {self.path})

    def test_missing_license_inventory_fails(self):
        with tempfile.TemporaryDirectory() as temporary:
            with self.assertRaisesRegex(ValueError, "No locked dependencies"):
                inventory_licenses(Path(temporary), Path(temporary), {})


class LicenseEvidenceTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.cache = self.root / "cache"
        self.package = self.cache / "sample" / "1.0.0"
        self.package.mkdir(parents=True)
        self.lock = {"dependencies": {"net10.0": {"Sample": {"type": "Direct", "resolved": "1.0.0", "contentHash": "synthetic-hash"}}}}
        (self.root / "packages.lock.json").write_text(json.dumps(self.lock))
        self.policy = {"allowedExpressions": ["MIT"], "reviewedExceptions": {}}

    def declaration(self, kind, text):
        (self.package / "sample.nuspec").write_text(f'<package><metadata><license type="{kind}">{text}</license></metadata></package>')

    def test_allowlisted_expression_is_recorded(self):
        self.declaration("expression", "MIT")
        self.assertEqual("MIT", inventory_licenses(self.root, self.cache, self.policy)[0]["licenseDeclaration"])

    def test_unreviewed_declaration_is_rejected(self):
        self.declaration("expression", "GPL-3.0-only")
        with self.assertRaisesRegex(ValueError, "Unreviewed license"):
            inventory_licenses(self.root, self.cache, self.policy)

    def test_reviewed_text_is_accepted_but_changed_text_is_rejected(self):
        self.declaration("file", "LICENSE")
        text = self.package / "LICENSE"
        text.write_text("Synthetic reviewed terms")
        self.policy["reviewedExceptions"]["Sample/1.0.0"] = {"file": "LICENSE", "sha256": hashlib.sha256(text.read_bytes()).hexdigest(), "disposition": "fixture"}
        self.assertEqual("fixture", inventory_licenses(self.root, self.cache, self.policy)[0]["disposition"])
        text.write_text("Changed terms")
        with self.assertRaisesRegex(ValueError, "evidence changed"):
            inventory_licenses(self.root, self.cache, self.policy)

    def test_inconsistent_lock_hash_is_rejected(self):
        other = self.root / "other"
        other.mkdir()
        self.lock["dependencies"]["net10.0"]["Sample"]["contentHash"] = "different"
        (other / "packages.lock.json").write_text(json.dumps(self.lock))
        with self.assertRaisesRegex(ValueError, "Inconsistent locked"):
            inventory_licenses(self.root, self.cache, self.policy)


if __name__ == "__main__":
    unittest.main()
