"""Offline sign and verify with real disposable OpenSSL keys. No deployment secrets or network access."""
from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from control_runner import run
from product_release import signing
import sign_release
from test_release_provenance import MATERIALS, REVISION, prepare


def pair(directory, name='test', algorithm='Ed25519'):
    secret, public = directory / name, directory / (name + '.pub')
    secret.touch(mode=0o600)
    public.touch(mode=0o600)
    secret.write_bytes(signing.openssl('genpkey', '-algorithm', algorithm, data=b''))
    public.write_bytes(signing.openssl('pkey', '-pubout', data=secret.read_bytes()))
    return secret, public, signing.provenance.manifest.file_digest(public)


class SigningTests(unittest.TestCase):
    def setUp(self):
        self.directory = Path(self.enterContext(TemporaryDirectory()))
        self.keys = Path(self.enterContext(TemporaryDirectory()))
        self.enterContext(patch.object(signing.provenance, 'materials', return_value=MATERIALS))
        root, digest, expected = prepare(self.directory)
        self.secret, self.public, fingerprint = pair(self.keys)
        self.anchors = [str(root), REVISION, digest, expected, fingerprint]
        self.signature = self.directory / 'product.provenance.sig'

    def invoke(self, action, expected=0, key=None, anchors=None):
        if key is None:
            key = self.secret if action == 'sign' else self.public
        stdout, stderr = StringIO(), StringIO()
        with redirect_stdout(stdout), redirect_stderr(stderr):
            status = sign_release.main([action, *(anchors or self.anchors), str(key)])
        self.assertEqual(expected, status)
        if expected:
            self.assertEqual('', stdout.getvalue())
            self.assertEqual('Release signature or evidence unavailable or invalid.\n', stderr.getvalue())
        else:
            self.assertEqual('', stderr.getvalue())

    def test_Given_ExternalSigner_When_PrivateKeyRemoved_Then_IndependentVerificationPasses(self):
        self.invoke('sign')
        self.secret.unlink()
        self.assertEqual(64, self.signature.stat().st_size)
        self.assertEqual(0o600, self.signature.stat().st_mode & 0o777)
        self.invoke('verify')
        self.assertEqual([], list(self.directory.rglob('*.pem')))

    def test_Given_WrongSigner_When_SigningOrVerifying_Then_Reject(self):
        secret, public, fingerprint = pair(self.keys, 'other')
        self.invoke('sign', 1, secret)
        self.assertFalse(self.signature.exists())
        self.invoke('sign')
        self.invoke('verify', 1, public)
        self.invoke('verify', 1, public, [*self.anchors[:-1], fingerprint])

    def test_Given_LargeStatementWithinReportLimit_When_Signed_Then_VerifySameBytes(self):
        materials = [{'name': 'source/' + str(i), 'digest': {'sha256': 'f'*64}} for i in range(10000)]
        with TemporaryDirectory() as directory, patch.object(signing.provenance, 'materials', return_value=materials):
            root, digest, expected = prepare(Path(directory))
            self.assertGreater((root.parent / signing.provenance.STATEMENT).stat().st_size, 1024*1024)
            args = [str(root), REVISION, digest, expected, self.anchors[-1]]
            self.invoke('sign', anchors=args)
            self.invoke('verify', anchors=args)

    def test_Given_RelaxedReportAccess_When_Signing_Then_Reject(self):
        (self.directory / 'product.cdx.json').chmod(0o644)
        self.invoke('sign', 1)
        self.assertFalse(self.signature.exists())

    def test_Given_DifferentAlgorithm_When_KeyFingerprintMatches_Then_Reject(self):
        secret, _, fingerprint = pair(self.keys, 'other', 'Ed448')
        self.invoke('sign', 1, secret, [*self.anchors[:-1], fingerprint])
        self.assertFalse(self.signature.exists())

    def test_Given_SignatureSubstitutionOrTruncation_When_Verified_Then_Reject(self):
        self.invoke('sign')
        original = self.signature.read_bytes()
        for data in (original[:-1], original + b'!', bytes(64)):
            self.signature.write_bytes(data)
            self.invoke('verify', 1)

    def test_Given_ChangedStatementOrSubject_When_Verified_Then_Reject(self):
        self.invoke('sign')
        for name in ('product.provenance.json', 'product.cdx.json', 'product-managed.json'):
            path = self.directory / name
            original = path.read_bytes()
            path.write_bytes(original + b' ')
            self.invoke('verify', 1)
            path.write_bytes(original)
        (self.directory / 'hosts/extra').touch()
        self.invoke('verify', 1)

    def test_Given_ValidSecondStatement_When_FirstSignatureReused_Then_Reject(self):
        self.invoke('sign')
        source = signing.provenance
        path = self.directory / source.STATEMENT
        record = source.load(path)
        record['predicate']['runDetails']['builder']['version']['docker'] = '28.3.0'
        path.write_bytes(source.managed.encode(record))
        self.anchors[3] = source.sha256(record)
        source.verify(Path(self.anchors[0]), *self.anchors[1:4])
        self.invoke('verify', 1)

    def test_Given_ChangedTrustInput_When_Signing_Then_NoSignature(self):
        for index in range(1, 5):
            args = self.anchors.copy()
            args[index] = 'e'*len(args[index])
            self.invoke('sign', 1, anchors=args)
            self.assertFalse(self.signature.exists())

    def test_Given_ExposedLinkedOrColocatedKey_When_Signing_Then_Reject(self):
        self.secret.chmod(0o640)
        self.invoke('sign', 1)
        self.secret.chmod(0o600)
        linked = self.keys / 'linked'
        linked.symlink_to(self.secret)
        self.invoke('sign', 1, linked)
        self.invoke('sign', 1, self.secret.rename(self.directory / 'unexpected'))
        self.assertFalse(self.signature.exists())

    def test_Given_PriorSignature_When_Signing_Then_DoNotReplaceIt(self):
        self.signature.write_bytes(b'prior')
        self.invoke('sign', 1)
        self.assertEqual(b'prior', self.signature.read_bytes())

    def test_Given_ProviderTimeoutOrInvalidArguments_When_Called_Then_HideDiagnostics(self):
        with patch.object(signing, 'openssl', side_effect=subprocess.TimeoutExpired('sensitive', 1)):
            self.invoke('sign', 1)
        self.invoke('unexpected', 1)
        self.assertFalse(self.signature.exists())


if __name__ == '__main__':
    run(12)
