import copy
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
import prepare_provider_baseline as producer
from check_supply_chain import require_no_vulnerabilities, inventory_licenses
from prepare_provider_baseline import require_frozen_packages
from frozen_producer_audit import review_assets


class FrozenProducerAdvisoryTests(unittest.TestCase):
    """Reject diagnostics in the serviced build, including all previously permitted findings."""

    def setUp(self):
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

    def test_previously_approved_set_is_rejected_without_changing_input(self):
        original = copy.deepcopy(self.assets)
        with self.assertRaises(ValueError):
            review_assets(self.assets)
        self.assertEqual(original, self.assets)

    def test_single_historical_finding_is_rejected(self):
        for warning in self.assets["logs"]:
            with self.subTest(package=warning["libraryId"], code=warning["code"]):
                assets = {"libraries": self.assets["libraries"], "logs": [warning]}
                with self.assertRaises(ValueError):
                    review_assets(assets)

    def test_ordinary_restore_warning_cannot_be_silently_accepted(self):
        with self.assertRaises(ValueError):
            review_assets({"libraries": {}, "logs": [{"code": "NU1603", "level": "Warning"}]})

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
                    review_assets(assets)

    def single_warning(self):
        return {"libraries": copy.deepcopy(self.assets["libraries"]), "logs": [self.assets["logs"][-1].copy()]}

    def test_inconsistent_warning_fields_are_rejected(self):
        for field, value in (("code", "NU1902"), ("level", "Error"),
                             ("libraryId", "Microsoft.Extensions.Identity.Core")):
            with self.subTest(field=field):
                assets = self.single_warning()
                assets["logs"][-1][field] = value
                with self.assertRaises(ValueError):
                    review_assets(assets)

    def test_dependency_advisory_retrieval_failure_is_not_a_clean_result(self):
        assets = {"libraries": {}, "logs": []}
        assets["logs"].append({"code": "NU1900", "level": "Warning",
                               "message": "Error occurred while getting package vulnerability data: source unavailable."})
        with self.assertRaises(ValueError):
            review_assets(assets)

    def test_missing_or_malformed_native_warning_fields_are_rejected(self):
        for field in ("code", "level", "libraryId", "message"):
            for value in (None, "", [], 1):
                with self.subTest(field=field, value=value):
                    assets = self.single_warning()
                    assets["logs"][-1][field] = value
                    with self.assertRaises(ValueError):
                        review_assets(assets)
            with self.subTest(missing=field):
                assets = self.single_warning()
                del assets["logs"][-1][field]
                with self.assertRaises(ValueError):
                    review_assets(assets)

    def test_malformed_assets_and_supplied_log_collections_are_rejected(self):
        cases = [None, [], {}, {"libraries": None}, {"libraries": []}]
        for logs in (None, {}, "warning", [None], ["warning"]):
            cases.append({"libraries": self.assets["libraries"], "logs": logs})
        for assets in cases:
            with self.subTest(assets=assets):
                with self.assertRaises(ValueError):
                    review_assets(assets)

    def test_unrecognized_advisory_messages_are_rejected(self):
        message = self.assets["logs"][-1]["message"]
        variants = [message.replace("https://github.com/", "http://github.com/"),
                    message.replace("github.com/", "github.com.example/"),
                    message + " https://github.com/advisories/GHSA-47j5-f64q-w7xc",
                    message.replace("10.0.2", ""), "Known vulnerability"]
        for value in variants:
            with self.subTest(message=value):
                assets = self.single_warning()
                assets["logs"][-1]["message"] = value
                with self.assertRaises(ValueError):
                    review_assets(assets)

    def test_unbound_package_warning_is_rejected(self):
        key = "Microsoft.Bcl.Cryptography/10.0.2"
        for replacement in (None, {"type": "project"}, {}, "package"):
            with self.subTest(library=replacement):
                assets = self.single_warning()
                if replacement is None:
                    del assets["libraries"][key]
                else:
                    assets["libraries"][key] = replacement
                with self.assertRaises(ValueError):
                    review_assets(assets)

    def test_clean_native_assets_accept_absent_or_empty_logs(self):
        for assets in ({"libraries": self.assets["libraries"]},
                       {"libraries": self.assets["libraries"], "logs": []},
                       {"libraries": {}}, {"libraries": {}, "logs": []}):
            self.assertEqual([], review_assets(assets))

    def test_restore_errors_are_rejected_even_without_a_package(self):
        with self.assertRaises(ValueError):
            review_assets({"libraries": {}, "logs": [{"code": "NU1100", "level": "Error"}]})

    def test_unclassified_restore_diagnostics_are_rejected(self):
        for log in ({}, {"code": "other"}, {"message": "unclassified"}):
            with self.subTest(log=log), self.assertRaises(ValueError):
                review_assets({"libraries": {}, "logs": [log]})


class ProducerPreparationTests(unittest.TestCase):
    """Old evidence cannot survive an aborted preparation."""

    def test_failed_checkout_removes_previous_build_and_audit_evidence(self):
        with tempfile.TemporaryDirectory() as directory, patch.object(producer, "ROOT", Path(directory)):
            evidence = Path(directory, "artifacts/provider-compatibility")
            evidence.mkdir(parents=True)
            for name in ("baseline-build.json", "baseline-audit.json"):
                (evidence / name).write_text("prior")
            with patch.object(producer, "require_checkout", side_effect=ValueError("dirty")):
                with self.assertRaisesRegex(ValueError, "dirty"):
                    producer.prepare()
            self.assertEqual([], list(evidence.iterdir()))

    def test_servicing_input_change_during_restore_invalidates_receipts(self):
        with tempfile.TemporaryDirectory() as directory, patch.object(producer, "ROOT", Path(directory)):
            def restore(_, evidence, build, restore_only):
                self.assertTrue(restore_only and build.is_dir())
                evidence.mkdir(parents=True)
                (evidence / "baseline-audit.json").write_text("audit")

            with patch.object(producer, "PROJECT", Path(directory, "wrapper.csproj")), \
                    patch.object(producer, "servicing_digest", side_effect=["first", "changed"]), \
                    patch.object(producer, "require_checkout", return_value=Path(directory)), \
                    patch.object(producer, "build_producer", side_effect=restore):
                with self.assertRaisesRegex(ValueError, "servicing inputs changed"):
                    producer.prepare(restore_only=True)
            self.assertEqual([], list(Path(directory, "artifacts/provider-compatibility").iterdir()))
            self.assertEqual([], list(Path(directory, "bin/baseline").iterdir()))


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
