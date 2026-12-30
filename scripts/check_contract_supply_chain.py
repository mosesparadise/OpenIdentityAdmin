"""Verify the development toolchain and the reviewed component inventories for the delivered renderers."""
import gzip
import hashlib
import json
import os
import platform
from datetime import datetime, timezone
from pathlib import Path
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from renderer_evidence import digest, require_notices, reviewed_file
from verify_contrast_experiment import execute, install_cancellation_handler

ROOT = Path(__file__).resolve().parents[1]
PACKAGE = ROOT / 'src/frontend/IdentityPlatform.Admin.Contracts'
POLICY = ROOT / 'eng/contracts'


def inventory_toolchain(package=None, policy=None):
    package = PACKAGE if package is None else package
    policy = POLICY if policy is None else policy
    review = json.loads((policy / 'npm-review.json').read_text())
    lock_path = package / 'package-lock.json'
    if digest(lock_path) != review['lockSha256']:
        raise ValueError('npm dependency graph changed without a supply-chain review')
    lock = json.loads(lock_path.read_text())
    result = []
    for location, item in lock['packages'].items():
        if not location:
            continue
        name = item.get('name', location.rsplit('node_modules/', 1)[-1])
        if item.get('license') not in review['allowedExpressions'] or not item.get('integrity', '').startswith('sha512-'):
            raise ValueError('Unreviewed npm license or missing artifact integrity')
        if not item.get('resolved', '').startswith('https://registry.npmjs.org/'):
            raise ValueError('npm artifact has an unreviewed registry source')
        installed = package / location / 'package.json'
        if installed.exists():
            actual = json.loads(installed.read_text())
            if actual.get('name') != name or actual.get('version') != item['version'] or actual.get('license') != item['license']:
                raise ValueError('Installed package identity/license differs from its reviewed lock')
        else:
            host_os = {'Linux': 'linux', 'Darwin': 'darwin', 'Windows': 'win32'}.get(platform.system())
            host_cpu = {'x86_64': 'x64', 'AMD64': 'x64', 'aarch64': 'arm64'}.get(platform.machine())
            platform_key = f'{host_os}-{host_cpu}-{platform.libc_ver()[0]}'
            reviewed_exclusion = name in review.get('optionalPlatformExclusions', {}).get(platform_key, [])
            excluded = reviewed_exclusion or (item.get('os') and host_os not in item['os']) or (item.get('cpu') and host_cpu not in item['cpu'])
            if not item.get('optional') or not excluded:
                raise ValueError('Required npm dependency is not installed')
        result.append({'name': name, 'version': item['version'], 'license': item['license'], 'integrity': item['integrity']})
    return result



def require_generator_compatibility(package=None, policy=None):
    """Independently bind installed adapted bytes and upstream archive/version provenance."""
    package = PACKAGE if package is None else package
    policy = POLICY if policy is None else policy
    review = json.loads((policy / 'generator-compatibility.json').read_text())
    parser = 'node_modules/openapi-typescript/node_modules/@redocly/openapi-core'
    target = parser + '/lib/utils.js'
    if review.get('schemaVersion') != 2 or review.get('target') != target:
        raise ValueError('Unreviewed generator compatibility target')
    lock = json.loads((package / 'package-lock.json').read_text())['packages']
    expected = {parser: review['parserVersion'], 'node_modules/openapi-typescript': review['generatorVersion'],
                'node_modules/minimatch': review['matcherVersion'],
                'node_modules/openapi-typescript/node_modules/js-yaml': review['yamlVersion']}
    for location, version in expected.items():
        if lock[location]['version'] != version or json.loads((package / location / 'package.json').read_text())['version'] != version:
            raise ValueError('Generator compatibility version differs')
    if lock[parser]['integrity'] != review['upstreamIntegrity']:
        raise ValueError('Generator parser archive differs from review')
    source = (package / target).read_bytes()
    if hashlib.sha256(source).hexdigest() != review['patchedSha256']:
        raise ValueError('Generator compatibility patch is missing or changed')
    adapter = (package / 'tooling/generator-header-matcher.cjs').read_bytes()
    if hashlib.sha256(adapter).hexdigest() != review['adapterSha256']:
        raise ValueError('Generator header matcher differs from its review')
    before, after = review['before'].encode(), adapter.rstrip()
    if source.count(after) != 1 or hashlib.sha256(source.replace(after, before)).hexdigest() != review['originalSha256']:
        raise ValueError('Generator compatibility patch is not the reviewed header matcher adaptation')


def verify_renderers():
    review = json.loads((POLICY / 'viewer-review.json').read_text())
    selected = POLICY / review['selectedPackagesAssessment']
    assessment = json.loads(selected.read_text())
    if assessment['inventoryComplete'] is not True:
        raise ValueError('Protected viewers require a complete selected component inventory')
    directory = selected.parent
    notices = json.loads(reviewed_file(directory, assessment['notices']['manifest']).read_text())
    bundle = reviewed_file(directory, assessment['notices']['bundle'])
    if digest(bundle) != notices['bundleSha256']:
        raise ValueError('Selected notice manifest names a different delivered notice bundle')
    require_shipped_notice(bundle)
    packages = {'scalar': 'IdentityPlatform.Vendor.Scalar', 'swagger': 'IdentityPlatform.Vendor.SwaggerUI'}
    versions = {node.get('Include'): node.get('Version') for node in ET.parse(ROOT / 'Directory.Packages.props').findall('.//PackageVersion')}
    cache = Path(os.environ.get('NUGET_PACKAGES', str(Path.home() / '.nuget/packages')))
    if assessment['renderers'].keys() != packages.keys():
        raise ValueError('Incomplete selected renderer package inventory')
    npm_packages = {}
    for name, package in packages.items():
        record = assessment['renderers'][name]
        if record['packageId'] != package or versions.get(package) != record['version']:
            raise ValueError('Renderer version changed without embedded-component provenance review')
        restored = cache / package.lower() / record['version']
        archive = restored / f"{package.lower()}.{record['version']}.nupkg"
        assembly_name = 'Scalar.AspNetCore' if name == 'scalar' else 'Swashbuckle.AspNetCore.SwaggerUI'
        assembly = f'lib/net10.0/{assembly_name}.dll'
        if digest(archive) != record['archiveSha256'] or record['assemblyPath'] != assembly:
            raise ValueError('Renderer archive or assembly identity differs from review')
        with zipfile.ZipFile(archive) as content:
            if content.namelist().count(assembly) != 1 or hashlib.sha256(content.read(assembly)).hexdigest() != record['assemblySha256']:
                raise ValueError('Packaged renderer assembly differs from review')
        if digest(restored / assembly) != record['assemblySha256']:
            raise ValueError('Installed renderer assembly differs from the reviewed package')
        inventory = json.loads(reviewed_file(directory, record['inventory']).read_text())
        wrappers = [(item['name'], item['version']) for item in inventory['components'] if item['type'] == 'nuget']
        if inventory.get('inventoryComplete') is not True or wrappers != [(package, record['version'])]:
            raise ValueError('Renderer component inventory is incomplete or belongs to a different wrapper')
        require_rebuild_evidence(directory, inventory, archive)
        if name == 'scalar':
            require_scalar_parser(directory, inventory)
        else:
            require_swagger_yaml(directory, inventory)
            delivered = [item for item in record['resources'] if item.get('httpPath')]
            if delivered != inventory['deliveredResources']:
                raise ValueError('Swagger delivered resources differ from the selected assessment')
        components = {}
        for item in inventory['components']:
            if item['type'] == 'npm':
                components.setdefault(item['name'], set()).add(item['version'])
        require_advisory_packages(inventory['advisoryPackages'], components)
        for component, releases in components.items():
            npm_packages.setdefault(component, set()).update(releases)
        historical = json.loads((POLICY / 'vendor' / (name + '.json')).read_text())
        for notice in historical['notices']:
            reviewed_file(POLICY / 'vendor', notice)
    declared = {('npm', name, version) for name, releases in npm_packages.items() for version in releases}
    declared.update(('nuget', name, versions[name]) for name in packages.values())
    require_notices(notices, bundle.read_bytes(), declared)
    request = reviewed_file(directory, assessment['advisoryRequest'])
    require_advisory_packages(json.loads(request.read_text()), npm_packages)
    return assessment, directory


def require_shipped_notice(bundle):
    project = ROOT / 'src/backend/IdentityPlatform.Admin.Bff/IdentityPlatform.Admin.Bff.csproj'
    entries = [node for node in ET.parse(project).findall('.//Content') if node.get('Link') == 'third-party-notices/viewers.txt']
    copy_modes = {'PreserveNewest', 'Always', 'IfDifferent'}
    if (len(entries) != 1 or (project.parent / entries[0].get('Include', '')).resolve() != bundle
            or any(entries[0].get(key) not in copy_modes for key in ('CopyToOutputDirectory', 'CopyToPublishDirectory'))):
        raise ValueError('BFF build and publish must ship the selected viewer notice bundle')


def require_rebuild_evidence(directory, inventory, archive):
    """Bind the selected frontend and middleware rebuild inputs to the local NuGet artifact."""
    evidence = inventory['rebuildEvidence']
    if not evidence or len({item['path'] for item in evidence}) != len(evidence):
        raise ValueError('Missing or duplicate selected renderer rebuild evidence')
    for item in evidence:
        reviewed_file(directory, item)
    if digest(reviewed_file(directory, inventory['localPackage'])) != digest(archive):
        raise ValueError('Restored viewer wrapper differs from the reviewed local package')


def require_swagger_yaml(directory, inventory):
    """Trace the parser through the two-build receipt to the served Swagger bundle."""
    base = 'swagger5341-dompurify351/'
    evidence = {item['path']: item for item in inventory['rebuildEvidence']}
    receipt, patch = base + 'build-receipt.json', base + 'yaml.patch'
    if not {receipt, patch, base + 'verify.py'}.issubset(evidence):
        raise ValueError('Missing Swagger YAML rebuild evidence')
    build = json.loads(reviewed_file(directory, evidence[receipt]).read_bytes())
    parser = build['js-yaml']
    module = parser['module']
    source = json.dumps({module['path']: module['sha256']}, sort_keys=True).encode()
    packages = [item for item in inventory['components'] if item['type'] == 'npm' and item['name'] == 'js-yaml']
    assets = [item for item in inventory['deliveredResources'] if item['httpPath'] == '/docs/swagger/swagger-ui-bundle.js']
    output = build['outputs']['rebuilt/swagger-ui-bundle.js']
    changes = ['node_modules/dompurify/dist/purify.es.mjs', 'node_modules/js-yaml/dist/js-yaml.mjs']
    if (parser['version'] != '4.3.3' or inventory['advisoryPackages'].get('js-yaml') != ['4.3.3']
            or build['inputs']['yamlPatchSha256'] != digest(reviewed_file(directory, evidence[patch]))
            or build['verification']['patchedCleanInstallBuildsCompared'] != 2
            or build['verification'].get('bundleChangedInputFiles') != changes
            or module['path'] != 'dist/js-yaml.mjs' or len(packages) != 1
            or packages[0]['version'] != parser['version'] or packages[0]['lockPath'] != 'node_modules/js-yaml'
            or packages[0]['lockIntegrity'] != parser['integrity'] or packages[0]['installedIntegrity'] != parser['integrity']
            or packages[0]['sourceInputFiles'] != 1 or packages[0]['sourceInputSetSha256'] != hashlib.sha256(source).hexdigest()
            or len(assets) != 1 or any(assets[0][key] != output[key] for key in ('bytes', 'sha256'))):
        raise ValueError('Unexpected Swagger YAML source, package or bundle')


def require_scalar_parser(directory, inventory):
    """Bind the remediation to emitted sources as well as the selected advisory versions."""
    required = {'scalar-wrapper/build.py', 'scalar-wrapper/Wrapper.csproj.in', 'scalar-wrapper/graph.json.gz',
                'scalar177-reproduction/rebuild.py', 'scalar177-reproduction/proof.json',
                'scalar177-reproduction/webpack-stats.json.gz', 'scalar219-bundle-inventory.json'}
    evidence = {item['path']: item for item in inventory['rebuildEvidence']}
    if not required.issubset(evidence):
        raise ValueError('Missing Scalar rebuild inputs or module graph')
    path = reviewed_file(directory, evidence['scalar-wrapper/graph.json.gz'])
    graph = json.loads(gzip.decompress(path.read_bytes()))
    modules = [item['name'] for item in graph['modules']]
    for package, version, count in [('parse5', '8.1.1', 13), ('entities', '9.0.0', 4)]:
        prefix = f'../../node_modules/.pnpm/{package}@{version}/node_modules/{package}/'
        matches = [name for name in modules if f'/{package}@' in name or f'/node_modules/{package}/' in name]
        if (inventory['advisoryPackages'].get(package) != [version] or len(matches) != count
                or len(set(matches)) != count or any(not name.startswith(prefix) for name in matches)):
            raise ValueError(f'Unexpected Scalar {package} modules or inventory')
        if package == 'parse5' and prefix + 'dist/tokenizer/preprocessor.js' not in matches:
            raise ValueError('Missing Scalar tokenizer preprocessor')


def require_advisory_packages(actual, expected):
    if not expected or not isinstance(actual, dict) or actual.keys() != expected.keys():
        raise ValueError('Selected advisory request differs from the component inventory')
    for name, releases in actual.items():
        if not name or not isinstance(releases, list) or not all(isinstance(version, str) and version for version in releases):
            raise ValueError('Malformed selected component versions')
        if len(releases) != len(set(releases)) or set(releases) != expected[name]:
            raise ValueError('Selected advisory versions differ from the component inventory')


def require_reviewed_advisories(current, reviewed):
    if not isinstance(current, dict):
        raise ValueError('Malformed viewer advisory response')
    identities = set()
    for name, advisories in current.items():
        if not isinstance(advisories, list) or not advisories:
            raise ValueError('Malformed viewer advisory package entry')
        for advisory in advisories:
            if not isinstance(advisory, dict) or not isinstance(advisory.get('id'), int) or advisory['id'] in identities:
                raise ValueError('Missing or duplicate viewer advisory identity')
            identities.add(advisory['id'])
            if advisory not in reviewed.get(name, []):
                raise ValueError('New or changed viewer advisory requires bounded source review')


def check_viewer_advisories(assessment, directory):
    review = json.loads((POLICY / 'viewer-review.json').read_text())
    for file, expected in review['configurationHashes'].items():
        if digest(ROOT / file) != expected:
            raise ValueError('Viewer configuration changed without revisiting advisory dispositions')
    request_file = POLICY / 'vendor/viewer-advisory-request.json'
    response_file = POLICY / 'vendor/viewer-advisory-response.json'
    if digest(request_file) != review['requestSha256'] or digest(response_file) != review['responseSha256']:
        raise ValueError('Reviewed candidate advisory evidence changed')
    request_file = reviewed_file(directory, assessment['advisoryRequest'])
    response_file = reviewed_file(directory, assessment['advisoryResponse'])
    request = urllib.request.Request('https://registry.npmjs.org/-/npm/v1/security/advisories/bulk',
                                     data=request_file.read_bytes(), headers={'Content-Type': 'application/json'}, method='POST')
    with urllib.request.urlopen(request, timeout=30) as response:
        current = json.load(response)
    require_reviewed_advisories(current, json.loads(response_file.read_text()))
    return {'queriedUtc': datetime.now(timezone.utc).isoformat(), 'scope': review['scope'],
            'inventoryComplete': assessment['inventoryComplete'], 'protectedProfileAcceptance': assessment['protectedProfileAcceptance'],
            'externalRelease': assessment['externalRelease'],
            'selectedRequestSha256': digest(request_file), 'advisories': current}


NUGET_VULNERABILITY_INDEX = 'https://api.nuget.org/v3/vulnerabilities/index.json'
NUGET_VULNERABILITY_PAGES = 'https://api.nuget.org/v3-vulnerabilities/'


def fetch_nuget_json(url):
    with urllib.request.urlopen(url, timeout=30) as response:
        data = response.read()
        if response.headers.get('Content-Encoding') == 'gzip' or data.startswith(b'\x1f\x8b'):
            data = gzip.decompress(data)
        return json.loads(data)


def check_nuget_advisories(assessment, directory):
    """Scan the original wrapper IDs as well as restored IDs after local repackaging."""
    reviewed = json.loads(reviewed_file(directory, assessment['nugetAdvisoryAssessment']).read_bytes())
    selected = {item['packageId']: item['version'] for item in assessment['renderers'].values()}
    upstream = {'Scalar.AspNetCore': '2.19.0', 'Swashbuckle.AspNetCore.SwaggerUI': '11.0.1'}
    if reviewed['selectedPackages'] != selected or reviewed['upstreamPackages'] != upstream:
        raise ValueError('NuGet advisory review does not cover the selected and upstream wrappers')
    names = {name.lower() for name in selected | reviewed['upstreamPackages']}
    accepted = {name: [finding for page in reviewed['pages'] for finding in page['selectedPackageEntries'].get(name, [])]
                for name in names}
    index = fetch_nuget_json(NUGET_VULNERABILITY_INDEX)
    if not isinstance(index, list) or not any(page.get('@name') == 'base' for page in index):
        raise ValueError('NuGet vulnerability catalog lacks the base page')
    for page in index:
        url = page['@id']
        if not url.startswith(NUGET_VULNERABILITY_PAGES):
            raise ValueError('Unexpected NuGet advisory page URL')
        current = fetch_nuget_json(url)
        if not isinstance(current, dict):
            raise ValueError('Malformed NuGet advisory page')
        for name in names.intersection(current):
            if not isinstance(current[name], list) or any(item not in accepted[name] for item in current[name]):
                raise ValueError('New or changed NuGet wrapper advisory requires review')
    return {'queriedUtc': datetime.now(timezone.utc).isoformat(), 'selectedPackages': selected,
            'upstreamPackages': reviewed['upstreamPackages'], 'index': index}


def main():
    install_cancellation_handler()
    inventory = inventory_toolchain()
    require_generator_compatibility()
    assessment, directory = verify_renderers()
    viewer_advisories = check_viewer_advisories(assessment, directory)
    nuget_advisories = check_nuget_advisories(assessment, directory)
    # A nonzero audit exit, acquisition error, absent report or any advisory fails this gate.
    audit = json.loads(execute(['npm', 'audit', '--prefix', str(PACKAGE), '--json'], os.environ.copy(), timeout=60, capture=True))
    if audit.get('auditReportVersion') != 2 or audit.get('vulnerabilities') != {} or audit.get('metadata', {}).get('vulnerabilities', {}).get('total') != 0:
        raise ValueError('npm advisory report is incomplete or contains vulnerabilities')
    output = ROOT / 'artifacts/contracts/supply-chain'
    output.mkdir(parents=True, exist_ok=True)
    (output / 'viewer-nuget-advisories.json').write_text(json.dumps(nuget_advisories, indent=2) + '\n')
    (output / 'npm-audit.json').write_text(json.dumps(audit, indent=2) + '\n')
    (output / 'npm-inventory.json').write_text(json.dumps(inventory, indent=2) + '\n')
    (output / 'viewer-candidate-advisories.json').write_text(json.dumps(viewer_advisories, indent=2) + '\n')
    print(f'Reviewed {len(inventory)} locked npm entries and exact renderer archives; selected renderer inventories and the current advisory request verified.')


if __name__ == '__main__':
    main()
