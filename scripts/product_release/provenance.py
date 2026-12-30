"""Reconstruct an in-toto release statement from committed materials and the verified local publication."""
import hashlib
from pathlib import Path
import platform
import re
import subprocess
from tempfile import TemporaryDirectory

from . import images, inspect_images, managed, manifest, publish, sbom, stores
from .contents import HOSTS, read, require

REPOSITORY = 'https://github.com/mosesparadise/OpenIdentityAdmin'
DEFINITION = REPOSITORY + '/blob/main/specs/080-release-integrity/provenance.md'
BUILDER = REPOSITORY + '/blob/main/scripts/prepare_release.py'
STATEMENT = 'product.provenance.json'
BILL = 'product.cdx.json'
REPORT_LIMIT = 2 * 1024 * 1024
BUILD_INPUTS = ('src', 'eng', 'scripts', '.github/workflows/verify.yml', '.editorconfig',
                'Directory.Build.props', 'Directory.Packages.props', 'global.json', 'NuGet.Config')


def sha256(value):
    return hashlib.sha256(managed.encode(value)).hexdigest()


def versions(sdk, engine, buildx, python):
    result = dict(dotnet=sdk, docker=engine, buildx=buildx, python=python)
    for value in result.values():
        require(isinstance(value, str) and re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+(?:[-+][A-Za-z0-9.-]+)?', value))
    require(sdk.startswith('10.'))
    return result


def tools():
    def output(*command):
        return subprocess.check_output(command, cwd=publish.ROOT, stderr=subprocess.DEVNULL,
                                       text=True, timeout=30).strip()
    buildx = output(*images.DOCKER, 'buildx', 'version').split()
    require(buildx[0] == 'github.com/docker/buildx')
    return versions(output('dotnet', '--version'), output(*images.DOCKER, 'version', '--format', '{{.Server.Version}}'),
                    buildx[1].removeprefix('v'), platform.python_version())


def start():
    """Capture the builder before publication. Reject changed tracked inputs and untracked source files."""
    revision = publish.revision()
    for args in (('diff', '--no-ext-diff', '--name-only', revision), ('ls-files', '--others', '--exclude-standard')):
        changed = subprocess.check_output(['git', '--no-replace-objects', *args, '--', *BUILD_INPUTS],
                                          cwd=publish.ROOT, timeout=60, stderr=subprocess.DEVNULL)
        require(not changed)
    return revision, tools()


def image_dependency(reference):
    uri, digest = reference.split('@sha256:')
    require(uri and re.fullmatch('[a-f0-9]{64}', digest))
    return {'uri': 'oci://' + uri, 'digest': {'sha256': digest}}


def materials(revision, reports):
    """Bind the source tree, member digests, pinned exercise images and base manifest."""
    require(re.fullmatch('[a-f0-9]{40}', revision))
    with TemporaryDirectory() as temp:
        source = Path(temp)
        publish.snapshot(source, revision, BUILD_INPUTS)
        require(all((source / path).exists() for path in BUILD_INPUTS))
        files = {p.relative_to(source).as_posix(): manifest.file_digest(p) for p in source.rglob('*') if p.is_file()}
        source_uri = 'git+' + REPOSITORY + '.git@' + revision
        result = [{'uri': source_uri, 'digest': {'gitCommit': revision}},
                  {'name': 'build-inputs.json', 'digest': {'sha256': sha256(files)}}]
        for project, suffix in (('ui', 'Ui'), ('contracts', 'Contracts')):
            path = 'src/frontend/IdentityPlatform.Admin.' + suffix + '/package-lock.json'
            require(reports['javascript']['projects'][project]['lockSha256'] == files[path])
        for path in sorted(files):
            if path.endswith(('/packages.lock.json', '/package-lock.json', '.nupkg')) or path in BUILD_INPUTS:
                result.append({'name': path, 'digest': {'sha256': files[path]}})
        pin = read(source / 'scripts/product_release/aspnet-base.json')
        require(pin == inspect_images.PIN and pin['base'] == reports['system']['base'])
        result.append(image_dependency(pin['base']))
        for provider, setup in sorted(stores.native.SETUPS.items()):
            path = source / setup.relative_to(stores.native.ROOT)
            reference = stores.native.image_reference(provider, path.read_text())
            require(reports['external']['profiles'][provider]['exerciseImage'] == reference)
            result.append(image_dependency(reference))
    return result


def subjects(reports, bill, release):
    result = {'hosts/release.json': release, BILL: sha256(bill)}
    for name in sbom.SOURCES:
        result[f'product-{name}.json'] = sha256(reports[name])
    for role in HOSTS:
        result['docker-config/' + role] = reports['images']['images'][role].removeprefix('sha256:')
    return [{'name': name, 'digest': {'sha256': result[name]}} for name in sorted(result)]


def statement(revision, release, reports, bill, versions_used):
    require(sbom.check_inputs(reports) == (revision, release))
    sbom.verify(bill, reports)
    require(versions(versions_used['dotnet'], versions_used['docker'], versions_used['buildx'],
                     versions_used['python']) == versions_used)
    definition = {'buildType': DEFINITION, 'externalParameters': {'revision': revision},
                  'internalParameters': {'platform': inspect_images.PIN['platform']},
                  'resolvedDependencies': materials(revision, reports)}
    return {'_type': 'https://in-toto.io/Statement/v1', 'subject': subjects(reports, bill, release),
            'predicateType': 'https://slsa.dev/provenance/v1',
            'predicate': {'buildDefinition': definition, 'runDetails': {'builder': {
                'id': BUILDER, 'version': versions_used}}}}


def load(path):
    """Require canonical, single-link reports in the operator-controlled publication workspace."""
    info = manifest.regular(path)
    require(0 < info.st_size <= REPORT_LIMIT and not info.st_mode & 0o077)
    data = read(path)
    require(sha256(data) == manifest.file_digest(path))
    return data


def verify(root, revision, release, statement_digest):
    """Use independent publication anchors. This alone does not authenticate the builder."""
    manifest.verify(root, revision, release)
    directory = root.parent
    reports = {key: load(directory / f'product-{key}.json') for key in sbom.SOURCES}
    bill = load(directory / BILL)
    actual = load(directory / STATEMENT)
    require(sha256(actual) == statement_digest)
    versions_used = actual['predicate']['runDetails']['builder']['version']
    expected = statement(revision, release, reports, bill, versions_used)
    require(managed.encode(actual) == managed.encode(expected))
    manifest.verify(root, revision, release)
    return sha256(actual)


def create(root, revision, release, reports, bill, builder):
    require(start() == (revision, builder))
    record = statement(revision, release, reports, bill, builder)
    expected = managed.write(root.parent / STATEMENT, record)
    require(verify(root, revision, release, expected) == expected)
    return expected
