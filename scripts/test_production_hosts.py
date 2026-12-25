"""Reject launch overrides and wrong startup failure categories without retaining process output."""
from contextlib import nullcontext
from pathlib import Path
import subprocess
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import production as policy

RECEIPT = {"images": {"issuer": "sha256:" + "a" * 64}}


def config(role="issuer", provider="PostgreSql"):
    return {"Entrypoint": ["dotnet", policy.HOSTS[role] + ".dll"], "WorkingDir": "/app",
            "Env": [*policy.PIN["environment"], "HOME=/tmp", "TMPDIR=/tmp", "DOTNET_EnableDiagnostics=0",
                    *policy.environment(role, provider)]}


class EnvironmentTests(unittest.TestCase):
    def test_Given_packaged_services_When_created_Then_both_host_models_are_production_with_one_role_store(self):
        for role in ("issuer", "api", "bff", "worker"):
            for provider in ("PostgreSql", "SqlServer"):
                candidate = config(role, provider)
                policy.check_startup(candidate, role, provider)
                env = candidate["Env"]
                self.assertIn("DOTNET_ENVIRONMENT=Production", env)
                self.assertIn("ASPNETCORE_ENVIRONMENT=Production", env)
                self.assertIn("AllowedHosts=" + role + ".release.invalid", env)
                stores = [value.split("=")[0] for value in env if value.startswith("ConnectionStrings")]
                self.assertEqual(["ConnectionStrings__adminsessions" if role == "bff" else "ConnectionStrings__platform"], stores)

    def test_Given_unexpected_environment_When_checked_Then_reject_even_alias_or_duplicate(self):
        for value in ("AllowedHosts=*", "DOTNET_ENVIRONMENT=Production", "aspnetcore_environment=Development",
                      "DOTNET_STARTUP_HOOKS=unexpected", "LocalDemo__Enabled=true", "localdemo:enabled=true",
                      "ASPNETCORE_FORWARDEDHEADERS_ENABLED=true", "OTEL_EXPORTER_OTLP_ENDPOINT=unexpected",
                      "HTTP_PROXY=unexpected", "ConnectionStrings__adminsessions=unexpected", "Pilot__Enabled=true"):
            candidate = config()
            candidate["Env"].append(value)
            with self.assertRaises(ValueError):
                policy.check_startup(candidate, "issuer", "PostgreSql")

    def test_Given_changed_command_or_provider_When_checked_Then_reject_before_start(self):
        for change in ({"Entrypoint": ["sh"]}, {"WorkingDir": "/tmp"}, {"Cmd": ["--initialize-pilot"]},
                       {"Env": config(provider="SqlServer")["Env"]}, {"Healthcheck": {"Test": ["CMD", "true"]}}):
            with self.assertRaises(ValueError):
                policy.check_startup({**config(), **change}, "issuer", "PostgreSql")
        with self.assertRaises(ValueError):
            policy.environment("migrator", "PostgreSql")

    def test_Given_client_configuration_When_creating_Then_use_empty_ephemeral_client_profile(self):
        def inspect(args, *, env, **kwargs):
            directory = Path(env["DOCKER_CONFIG"])
            self.assertEqual([], list(directory.iterdir()))
            return directory

        with patch("subprocess.run", side_effect=inspect):
            directory = policy.runtime.command("create", "candidate")
        self.assertFalse(directory.exists())

    def test_Given_rejected_configuration_When_reason_or_exit_differs_Then_no_credit(self):
        candidate = config()
        candidate["Env"].append(policy.DEMO)
        denial = policy.DENIALS[policy.DEMO]
        for status, out, error in ((0, b"", denial), (2, b"", b"Invalid database configuration."),
                                   (2, b"unexpected", denial), (2, b"", denial + b"unexpected")):
            context = nullcontext(("container", {"Config": candidate}))
            with patch.object(policy.runtime, "isolated", return_value=context), patch("subprocess.run") as run_process:
                run_process.return_value = subprocess.CompletedProcess([], status, out, error)
                with self.assertRaises(ValueError):
                    policy.reject_activation(RECEIPT, "issuer", "PostgreSql", policy.DEMO)


if __name__ == "__main__":
    run(5)
