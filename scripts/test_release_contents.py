"""Mutate disposable copies of the real published package. Never write to the supplied outputs."""
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import sys
import unittest

from control_runner import run
from product_release import contents, publish


class ProductContentsTests(unittest.TestCase):
    """Use real settings and dependency metadata, with tiny stand-ins for the required nonempty binaries."""

    def setUp(self):
        self.root = Path(self.enterContext(TemporaryDirectory()))
        self.hosts = self.root / "hosts"
        self.issuer = self.hosts / "issuer"
        for original in HOSTS.rglob("*"):
            if original == HOSTS / "release.json":
                continue
            copy = self.hosts / original.relative_to(HOSTS)
            if original.is_dir():
                copy.mkdir(parents=True, exist_ok=True)
            else:
                copy.write_bytes(original.read_bytes() if original.suffix == ".json" else b"fixture")
        self.verify()

    def verify(self, source=publish.ROOT):
        contents.validate(source, self.hosts, publish.HOSTS)

    def reject(self):
        with self.assertRaisesRegex(ValueError, "^Product package validation failed$"):
            self.verify()

    def test_Given_current_output_When_validated_Then_all_five_hosts_pass(self):
        contents.validate(publish.ROOT, HOSTS, publish.HOSTS, published=True)

    def test_Given_mixed_runtime_When_validated_Then_malformed_and_override_inputs_fail(self):
        file = next(self.issuer.glob("*.runtimeconfig.json"))
        valid = file.read_text()
        for change in ('{}', '{', valid.replace('net10.0', 'net9.0'), valid.replace('"tfm":', '"tfm":"net9.0","tfm":'),
                       valid.replace('Microsoft.AspNetCore.App', 'Microsoft.NETCore.App'),
                       valid.replace('"tfm":', '"rollForward":"Major","tfm":'), valid.replace('false', 'true')):
            file.write_text(change)
            self.reject()

    def test_Given_missing_database_payload_When_metadata_survives_Then_each_provider_fails(self):
        files = [self.issuer / (name + ".dll") for name in (
            "Microsoft.Data.SqlClient", "Npgsql", "IdentityPlatform.Database.SqlServer",
            "IdentityPlatform.Database.PostgreSql", "Npgsql.EntityFrameworkCore.PostgreSQL",
            "Microsoft.EntityFrameworkCore.SqlServer")]
        files += list((self.issuer / "runtimes/unix").rglob("Microsoft.Data.SqlClient.dll"))
        files += list((self.hosts / "migrator").glob("IdentityPlatform.Migrations.*.dll"))
        self.assertEqual(9, len(files))
        for file in files:
            file.unlink()
            self.reject()
            file.write_bytes(b"restored")

    def test_Given_orphaned_provider_When_file_remains_Then_graph_still_fails(self):
        file = next(self.issuer.glob("*.deps.json"))
        deps = json.loads(file.read_bytes())
        graph = next(iter(deps["targets"].values()))
        node = next(value for key, value in graph.items() if key.startswith("Npgsql/"))
        node["runtime"].clear()
        file.write_text(json.dumps(deps))
        self.reject()

    def test_Given_extra_content_When_validated_Then_unexpected_files_and_links_fail(self):
        for path in ("AppSettings.Production.JSON", "runtimes/.env", "private.pfx", "IdentityPlatform.Sample.Api.dll",
                     "IdentityPlatform.Migrations.SqlServer.dll", "identity.runtimeconfig.dev.json"):
            file = self.issuer / path
            file.write_bytes(b"fixture")
            self.reject()
            file.unlink()
        (self.issuer / "linked.dll").symlink_to(self.issuer / "Npgsql.dll")
        self.reject()

    def test_Given_modified_source_and_output_When_settings_match_Then_unsafe_defaults_still_fail(self):
        file = self.issuer / "appsettings.json"
        original = json.loads(file.read_bytes())
        for key in ("ConnectionStrings", "LocalDemo"):
            file.write_text(json.dumps({**original, key: {"Synthetic": "never print"}}))
            self.reject()
            with self.assertRaisesRegex(ValueError, "^Unexpected published host contents$"):
                contents.check_settings(self.issuer, self.issuer, "issuer")


if __name__ == "__main__":
    HOSTS = Path(sys.argv.pop(1))
    run(6)
