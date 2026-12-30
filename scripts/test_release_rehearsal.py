"""Require real publication checks and separate, disposable signer and verifier processes."""
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import external, provenance as p
import rehearse_release as rehearsal
from test_release_provenance import TOOLS
from test_release_sbom import fixture


def candidate(root):
    """Make an explicitly synthetic publication with the current commit's real source materials."""
    revision = p.publish.revision()
    for role, assembly in p.HOSTS.items():
        (root / role).mkdir(parents=True)
        (root / role / (assembly + '.dll')).write_bytes(b'synthetic')
    digest = p.manifest.create(root, revision)
    reports = fixture()
    reports['system']['base'] = p.inspect_images.PIN['base']
    reports['external'] = external.inventory(revision, digest)
    for name, policy in [('ui', 'admin-ui'), ('contracts', 'contracts')]:
        lock = p.read(p.publish.ROOT / 'eng' / policy / 'npm-review.json')['lockSha256']
        reports['javascript']['projects'].setdefault(name, {})['lockSha256'] = lock
    for name, report in reports.items():
        report['revision'] = revision
        if name != 'javascript':
            report['digest' if name == 'images' else 'release'] = digest
        p.managed.write(root.parent / f'product-{name}.json', report)
    bill = p.sbom.build(reports)
    p.managed.write(root.parent / p.BILL, bill)
    with patch.object(p, 'start', return_value=(revision, TOOLS)):
        statement = p.create(root, revision, digest, reports, bill, TOOLS)
    return revision, digest, statement


class RehearsalTests(unittest.TestCase):
    def test_Given_SyntheticPublication_When_Rehearsed_Then_IndependentProcessesVerify(self):
        with TemporaryDirectory() as work:
            root = Path(work) / 'hosts'
            anchors = candidate(root)
            command = rehearsal.command

            def inspect(script, *args):
                if args[0] == 'verify':
                    self.assertFalse(calls.call_args_list[0].args[-1].parent.exists())
                command(script, *args)

            with patch.object(rehearsal, 'command', side_effect=inspect) as calls:
                rehearsal.exercise(root, anchors)
            signer, verifier = (call.args for call in calls.call_args_list)
            self.assertEqual(('sign_release.py', 'sign', root, *anchors), signer[:-2])
            self.assertEqual(('sign_release.py', 'verify', root, *anchors), verifier[:-2])
            self.assertEqual(signer[-2], verifier[-2])
            self.assertFalse(signer[-1].parent.exists())
            self.assertFalse(verifier[-1].parent.exists())
            self.assertEqual(64, (root.parent / 'product.provenance.sig').stat().st_size)

    def test_Given_SuccessfulPreparation_When_Orchestrated_Then_KeepPublicationChecksInOrder(self):
        with patch.object(rehearsal.prepare_release, 'prepare', return_value=('a', 'b', 'c')) as prepare, \
                patch.object(rehearsal, 'command') as call, redirect_stdout(StringIO()):
            rehearsal.rehearse()
        root = prepare.call_args.args[0]
        self.assertEqual([('test_release_contents.py', root), ('test_release_assets.py', root)],
                         [item.args for item in call.call_args_list[:2]])
        self.assertEqual(['sign', 'verify'], [item.args[1] for item in call.call_args_list[2:]])
        self.assertFalse(root.parent.exists())

    def test_Given_FailedStep_When_Orchestrated_Then_StopAndDisposeOwnedFiles(self):
        for count in range(4):
            failure = subprocess.CalledProcessError(1, 'synthetic')
            with patch.object(rehearsal.prepare_release, 'prepare', return_value=('a', 'b', 'c')) as prepare, \
                    patch.object(rehearsal, 'command', side_effect=[None]*count + [failure]) as call, \
                    self.assertRaises(subprocess.CalledProcessError):
                rehearsal.rehearse()
            self.assertEqual(count + 1, call.call_count)
            self.assertFalse(prepare.call_args.args[0].parent.exists())
            for item in call.call_args_list[2:]:
                self.assertFalse(item.args[-1].parent.exists())

    def test_Given_UnverifiedPublication_When_Orchestrated_Then_NoSigningKeyCreated(self):
        with patch.object(rehearsal.prepare_release, 'prepare', side_effect=ValueError), \
                patch.object(rehearsal.signing, 'openssl') as openssl, self.assertRaises(ValueError):
            rehearsal.rehearse()
        openssl.assert_not_called()

    def test_Given_AssetTimeout_When_Orchestrated_Then_ReapProcessGroupBeforeCleanup(self):
        with patch.object(rehearsal.prepare_release, 'prepare') as prepare, patch.object(rehearsal, 'exercise') as sign, \
                patch.object(subprocess, 'Popen') as launch, patch.object(rehearsal.os, 'killpg') as kill:
            process = launch.return_value.__enter__.return_value
            process.wait.side_effect = [0, subprocess.TimeoutExpired('assets', 780), -9]
            with self.assertRaises(subprocess.TimeoutExpired):
                rehearsal.rehearse()
            self.assertEqual(780, process.wait.call_args_list[1].kwargs['timeout'])
            self.assertEqual(3, process.wait.call_count)
            self.assertTrue(launch.call_args.kwargs['start_new_session'])
            kill.assert_called_once_with(process.pid, rehearsal.signal.SIGKILL)
            self.assertFalse(prepare.call_args.args[0].parent.exists())
            sign.assert_not_called()

    def test_Given_CiJob_When_Inspected_Then_ExerciseIsRequiredAndPrivate(self):
        workflow = (p.publish.ROOT / '.github/workflows/verify.yml').read_text()
        job = workflow.split('\n  supply-chain:')[1].split('\n  source-secrets:')[0]
        self.assertIn('run: python3 scripts/test_release_rehearsal.py', job)
        self.assertEqual(1, job.count('run: python3 scripts/rehearse_release.py'))
        lines = job.splitlines()
        step = lines.index('        run: python3 scripts/rehearse_release.py')
        self.assertTrue(lines[step-1].startswith('      - name: Publish and inspect five hosts'))
        self.assertTrue(lines[step+1].startswith('      - name:'))
        self.assertNotIn('continue-on-error', job)
        self.assertEqual(['path: artifacts/security/'], [s.strip() for s in job.splitlines() if 'path:' in s])


if __name__ == '__main__':
    run(6)
