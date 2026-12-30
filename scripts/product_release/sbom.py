"""Deterministic CycloneDX 1.6 release inventory. Only verified in-memory publication inputs are authoritative."""
import hashlib
import re
from urllib.parse import quote

from . import assets, external, licenses, managed
from .contents import HOSTS, require, unique

ROOT = 'release'
BASE = 'aspnet-base'
SOURCES = ('managed', 'browser', 'system', 'javascript', 'external', 'images', 'licenses')
PREFIX = 'openidentityadmin:'


def properties(values):
    return [{'name': PREFIX + key, 'value': values[key]} for key in sorted(values)]


def component(ref, kind, name, version=None, purl=None, digest=None, license_name=None, details=None):
    require(ref and name)
    result = {'bom-ref': ref, 'type': kind, 'name': name}
    if version is not None:
        require(isinstance(version, str) and version)
        result['version'] = version
    if purl:
        result['purl'] = purl
    if digest is not None:
        require(re.fullmatch('[a-f0-9]{64}|[a-f0-9]{128}', digest))
        result['hashes'] = [{'alg': 'SHA-256' if len(digest) == 64 else 'SHA-512', 'content': digest}]
    if license_name is not None:
        require(isinstance(license_name, str) and license_name.strip())
        result['licenses'] = [{'license': {'name': license_name}}]
    if details:
        result['properties'] = properties(details)
    return result


class Graph:
    """Keep resolved .NET references distinct per host, even when versions coincide."""
    def __init__(self):
        self.nodes = {}
        self.edges = {ROOT: set()}

    def add(self, row, parents=(), children=()):
        ref = row['bom-ref']
        require(ref != ROOT and self.nodes.setdefault(ref, row) == row)
        self.edges.setdefault(ref, set()).update(children)
        for parent in parents:
            self.edges.setdefault(parent, set()).add(ref)

    def render(self):
        refs = sorted(self.nodes)
        nodes = [self.nodes[key] for key in refs]
        edges = [{'ref': key, 'dependsOn': sorted(self.edges[key])} for key in sorted(self.edges)]
        return nodes, edges


def application(graph, hosts, images, licenses):
    require(hosts.keys() == images.keys() == HOSTS.keys())
    observed = {}
    for role, host in hosts.items():
        image = images[role]
        require(re.fullmatch('sha256:[a-f0-9]{64}', image))
        prefix = role + ':'
        graph.add(component(role, 'container', HOSTS[role], details={'imageId': image}),
                  [ROOT], [BASE, prefix + host['root']])
        for key, node in host['components'].items():
            name, version = managed.identity(key)
            ref = prefix + key
            if node['kind'] == 'nuget':
                package = 'pkg:nuget/' + name + '@' + version
                record = licenses[key]
                require(record['archiveSha512'] == node['archiveSha512'])
                observed.setdefault(key, []).append(role)
                item = component(ref, 'library', name, version, package, node['archiveSha512'], record['license'],
                                 {'obligation': record['obligation']})
            else:
                require(node['kind'] == 'project')
                kind = 'application' if key == host['root'] else 'library'
                item = component(ref, kind, name, version, digest=node['files'][name + '.dll'])
            graph.add(item, children=[prefix + child for child in node['dependsOn']])
    require(observed.keys() == licenses.keys())
    require(all(sorted(roles) == licenses[key]['hosts'] for key, roles in observed.items()))


def operating_system(graph, system):
    os = system['system']['os']
    graph.add(component(BASE, 'container', system['base'], details={'platform': system['platform']}))
    graph.add(component('os', 'operating-system', os['name'], os['version']), [BASE])
    for name, record in system['system']['packages'].items():
        version = record['version']
        ref = ('pkg:deb/ubuntu/' + quote(name, safe='') + '@' + quote(version, safe='') + '?arch=' + record['architecture']
               + '&distro=' + os['codename'])
        graph.add(component(ref, 'library', name, version, ref), ['os'])
    for name, version in system['system']['frameworks'].items():
        graph.add(component(name, 'framework', name, version), [BASE])
    for file in ('dotnet', 'LICENSE.txt', 'ThirdPartyNotices.txt'):
        graph.add(component('runtime:' + file, 'file', file, digest=system['system']['files'][file]['sha256']), [BASE])


def npm(name, version):
    return 'pkg:npm/' + quote(name, safe='/') + '@' + quote(version, safe='')


def frontend(graph, ui):
    targets = {'browser-script': 'app.js', 'browser-css': 'app.css'}
    distributed = {path: npm(row['name'], row['version']) for path, row in ui['packages'].items()
                   if row['usage'] in targets}
    for item in ui['packages'].values():
        if item['usage'] == 'toolchain':
            continue
        target = 'bff:IdentityPlatform.Admin.Ui.' + targets[item['usage']]
        ref = npm(item['name'], item['version'])
        children = [distributed[path] for paths in item['links'].values() for path in paths if path in distributed]
        graph.add(component(ref, 'library', item['name'], item['version'], ref, item['sha512'], item['license']),
                  [target], children)


def viewers(graph, report):
    require(report['viewers'].keys() == assets.VENDORS.keys())
    notice = report['notices']
    graph.add(component('viewer-notices', 'file', notice['path'], digest=notice['sha256']), ['bff'])
    licenses = unique([((i['type'], i['name'], i['version']), i['chosenLicense']) for i in notice['packages']])
    seen = set()
    for key, viewer in report['viewers'].items():
        wrapper = 'bff:' + viewer['wrapper']
        require(wrapper in graph.nodes and viewer['assembly'] == 'bff/' + assets.VENDORS[key])
        wrapper_node = graph.nodes[wrapper]
        wrapper_license = licenses[('nuget', wrapper_node['name'], wrapper_node['version'])]
        require(isinstance(wrapper_license, str) and wrapper_license.strip())
        require(wrapper_node['licenses'] == [{'license': {'name': wrapper_license}}])
        for resource in viewer['resources']:
            ref = 'embedded:' + resource['name']
            graph.add(component(ref, 'file', resource['name'], digest=resource['encodedSha256']), [wrapper])
        for item in viewer['packages']:
            name, version = item['name'], item['version']
            identity = item['type'], name, version
            selected = licenses[identity]
            seen.add(identity)
            if item['type'] == 'nuget':
                require(viewer['wrapper'] == name + '/' + version)
                continue
            require(item['type'] == 'npm')
            purl = npm(name, version)
            graph.add(component(key + ':' + purl, 'library', name, version, purl, license_name=selected), [wrapper])
    require(seen == licenses.keys())


def web(graph, reports):
    hosts = reports['managed']['hosts']
    browser = reports['browser']
    for role in ('issuer', 'bff'):
        file = HOSTS[role] + '.dll'
        host = hosts[role]
        listing = browser['hosts'][role + '/' + file]
        require(host['components'][host['root']]['files'][file] == listing['sha256'])
        for name, digest in listing['resources'].items():
            graph.add(component(role + ':' + name, 'file', name, digest=digest), [role + ':' + host['root']])
    frontend(graph, reports['javascript']['projects']['ui'])
    for viewer in browser['viewers'].values():
        node = hosts['bff']['components'][viewer['wrapper']]
        require(node['kind'] == 'nuget' and node['files'] == {viewer['assembly'].removeprefix('bff/'): viewer['sha256']})
    viewers(graph, browser)


def check_inputs(reports):
    require(reports.keys() == set(SOURCES))
    revision, release = reports['images']['revision'], reports['images']['digest']
    require(re.fullmatch('[0-9a-f]{40}', revision) and re.fullmatch('[0-9a-f]{64}', release))
    for key, data in reports.items():
        require(data['revision'] == revision)
        if key not in ('javascript', 'images'):
            require(data['release'] == release)
    require(reports['system']['images'] == reports['images']['images'])
    require(len(set(reports['images']['images'].values())) == len(HOSTS))
    require(reports['external']['components'].keys() == external.ROLES.keys())
    require(all(i['status'] == 'missing' for i in reports['external']['components'].values()))
    require(reports['licenses']['redistribution'] == 'unassessed')
    require(reports['licenses']['osPackagesPending'] == sorted(reports['system']['system']['packages']))
    licenses.validate(reports)
    return revision, release


def validate(document):
    """Check the release profile and complete graph, including the metadata root."""
    require(document.keys() == {'bomFormat', 'specVersion', 'version', 'metadata', 'components',
                                'dependencies', 'compositions'})
    require(document['bomFormat'] == 'CycloneDX' and document['specVersion'] == '1.6')
    require(type(document['version']) is int and document['version'] == 1)
    require(document['compositions'] == [{'aggregate': 'incomplete', 'assemblies': [ROOT]}])
    require(document['metadata']['component']['bom-ref'] == ROOT)
    refs = unique([(item['bom-ref'], item) for item in document['components']])
    require(ROOT not in refs)
    edges = unique([(item['ref'], item['dependsOn']) for item in document['dependencies']])
    require(edges.keys() == {ROOT, *refs})
    visited, pending = set(), [ROOT]
    while pending:
        ref = pending.pop()
        if ref not in visited:
            visited.add(ref)
            children = edges[ref]
            require(children == sorted(set(children)) and ref not in children and set(children) <= edges.keys())
            pending.extend(children)
    require(visited == edges.keys())


def build(reports):
    revision, release = check_inputs(reports)
    graph = Graph()
    application(graph, reports['managed']['hosts'], reports['images']['images'], reports['licenses']['nuget'])
    operating_system(graph, reports['system'])
    web(graph, reports)
    components, dependencies = graph.render()
    details = {'releaseManifestSha256': release, 'externalEvidenceMissing': ','.join(sorted(external.ROLES))}
    for key, report in reports.items():
        details[key + 'ReportSha256'] = hashlib.sha256(managed.encode(report)).hexdigest()
    root = component(ROOT, 'application', 'OpenIdentityAdmin', revision, details=details)
    document = {'bomFormat': 'CycloneDX', 'specVersion': '1.6', 'version': 1, 'metadata': {'component': root},
                'components': components, 'dependencies': dependencies,
                'compositions': [{'aggregate': 'incomplete', 'assemblies': [ROOT]}]}
    validate(document)
    return document


def verify(document, reports):
    validate(document)
    require(managed.encode(document) == managed.encode(build(reports)))
