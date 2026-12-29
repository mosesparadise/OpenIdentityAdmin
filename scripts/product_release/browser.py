"""Link the reviewed renderer inventories and browser resources to the published host files."""
import hashlib
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

from renderer_evidence import require_notices, reviewed_file
from . import assets, manifest, publish
from .contents import read, require, unique

NOTICE = 'bff/third-party-notices/viewers.txt'
WRAPPERS = {'scalar': 'IdentityPlatform.Vendor.Scalar', 'swagger': 'IdentityPlatform.Vendor.SwaggerUI'}
ROUTES = {
    'scalar': {'ScalarStaticAssets.' + name: '/docs/scalar/' + name
               for name in ('favicon.svg', 'scalar.aspnetcore.js', 'scalar.js')},
    'swagger': {'Swashbuckle.AspNetCore.SwaggerUI.node_modules.swagger_ui_dist.' + name: '/docs/swagger/' + name
                for name in ('swagger-ui.css', 'swagger-ui-bundle.js')},
}


def embedded(source, output):
    """Repeat the release comparison without relying on discarded localization intermediates."""
    actual, expected = assets.compare(source, output, assets.browser(source))
    require(assets.localization_names() <= actual[0].keys())
    actual[0] = {k: v for k, v in actual[0].items() if k not in assets.localization_names()}
    require(actual == expected)
    result = {}
    for role, name, resources in zip(('issuer', 'bff'), (assets.ISSUER, assets.BFF), actual[:2], strict=True):
        path = role + '/' + name + '.dll'
        result[path] = {'sha256': assets.digest(output / path), 'resources': resources}
    return result


def delivered(viewer_name, record, inventory):
    """Distinguish packaged resources from the reviewed subset exposed by the protected middleware."""
    public = {item['name']: item for item in record['resources'] if 'httpPath' in item}
    entries = unique([(item.get('resourceName', item.get('name')), item) for item in inventory['deliveredResources']])
    require({k: item['httpPath'] for k, item in public.items()} == ROUTES[viewer_name])
    require(public.keys() == entries.keys())
    for key, item in entries.items():
        require(all(item[field] == public[key][field] for field in ('sha256', 'encodedSha256', 'bytes')))
        if viewer_name == 'swagger' or 'httpPath' in item:
            require(item.get('httpPath') == public[key]['httpPath'])
    return [item if 'httpPath' in item else {k: item[k] for k in ('name', 'encodedSha256')}
            for item in record['resources']]


def identity(item):
    return item['type'], item['name'], item['version']


def viewer(directory, key, record, components, licenses):
    package, version = record['packageId'], record['version']
    file = assets.VENDORS[key]
    require(package == WRAPPERS[key] and record['assemblyPath'] == 'lib/net10.0/' + file)
    wrapper = package + '/' + version
    node = components[wrapper]
    require(node['kind'] == 'nuget' and node['files'] == {file: record['assemblySha256']})
    inventory = read(reviewed_file(directory, record['inventory']))
    require(inventory['inventoryComplete'] is True)
    archive = reviewed_file(directory, inventory['localPackage'])
    require(inventory['localPackage']['sha256'] == record['archiveSha256'])
    require(hashlib.sha512(archive.read_bytes()).hexdigest() == node['archiveSha512'])
    packages = unique([(identity(i), i['license']) for i in inventory['components']])
    require([item for item in packages if item[0] != 'npm'] == [('nuget', package, version)])
    require(len(packages) > 1)
    for item, license_info in packages.items():
        require(licenses.setdefault(item, license_info) == license_info)
    return {'wrapper': wrapper, 'assembly': 'bff/' + file, 'sha256': record['assemblySha256'],
            'inventorySha256': record['inventory']['sha256'], 'resources': delivered(key, record, inventory),
            'packages': [{'type': t, 'name': n, 'version': v} for t, n, v in sorted(packages)]}


def selected_license(item):
    """Check the two recorded licensing alternatives without choosing new terms."""
    declared = item['declaredLicense']
    if identity(item) == ('npm', 'format', '0.2.2'):
        require(declared == [{'type': 'MIT', 'url': 'http://sjs.mit-license.org'}])
        return 'MIT'
    if identity(item) == ('npm', 'dompurify', '3.5.1'):
        require(declared == '(MPL-2.0 OR Apache-2.0)')
        return 'Apache-2.0'
    require(isinstance(declared, str) and declared.strip())
    return declared


def notices(directory, output, bindings, licenses):
    bundle = reviewed_file(directory, bindings['bundle'])
    require(bundle == (directory / Path(publish.NOTICE).name).resolve())
    notice = read(reviewed_file(directory, bindings['manifest']))
    require(notice['bundleSha256'] == bindings['bundle']['sha256'])
    data = (output / NOTICE).read_bytes()
    require(data == bundle.read_bytes())
    require_notices(notice, data, licenses.keys())
    records = []
    for item in notice['packageRecords']:
        require(item['declaredLicense'] == licenses[identity(item)])
        require(item['chosenLicense'] == selected_license(item))
        records.append({**{k: item[k] for k in ('type', 'name', 'version', 'declaredLicense', 'chosenLicense')},
                        'sections': [s['sectionSha256'] for s in item['sections']]})
    return {'path': NOTICE, 'sha256': notice['bundleSha256'], 'manifestSha256': bindings['manifest']['sha256'],
            'packages': sorted(records, key=identity)}


def inventory(output, managed):
    """Accept only the in-memory result of the managed publication check for this release."""
    try:
        revision, digest = managed['revision'], managed['release']
        manifest.verify(output, revision, digest)
        with TemporaryDirectory() as temp:
            source = Path(temp)
            publish.snapshot(source, revision, ('src', assets.POLICY, publish.VENDOR))
            hosts = embedded(source, output)
            path = source / assets.ASSESSMENT
            assessment = read(path)
            require(assessment['inventoryComplete'] is True)
            components = managed['hosts']['bff']['components']
            licenses = {}
            viewers = {k: viewer(path.parent, k, assessment['renderers'][k], components, licenses)
                       for k in assets.VENDORS}
            attribution = notices(path.parent, output, assessment['notices'], licenses)
        manifest.verify(output, revision, digest)
        return {'schema': 1, 'revision': revision, 'release': digest, 'hosts': hosts,
                'viewers': viewers, 'notices': attribution}
    except (ValueError, TypeError, LookupError, OSError, AttributeError, RuntimeError, subprocess.SubprocessError):
        raise ValueError('Browser release inventory failed') from None
