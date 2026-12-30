"""Record license and notice evidence for distributed components without granting redistribution clearance."""
import hashlib
import os
from pathlib import Path
import re
from tempfile import TemporaryDirectory
import xml.etree.ElementTree as ET
import zipfile

from . import assets, javascript, managed, publish
from .contents import read, require

NOTICE = re.compile(r'(?:licen[sc]e|notice|copying|third[-_ ]?party|copyright)', re.I)
MAX_TEXT = 4 * 1024 * 1024
OBLIGATIONS = {
    'MIT': 'permission-and-copyright', 'ISC': 'permission-and-copyright',
    'Apache-2.0': 'license-changes-and-applicable-notice',
    'BSD-2-Clause': 'conditions-and-disclaimer', 'BSD-3-Clause': 'conditions-disclaimer-and-nonendorsement',
    '(MIT AND BSD-3-Clause)': 'both-mit-and-bsd-conditions',
    'PostgreSQL': 'copyright-permission-and-disclaimer',
    '0BSD': 'check-attribution-policy', 'Unlicense': 'review-public-domain-basis',
}


def member(archive, name):
    require(0 < archive.getinfo(name).file_size <= MAX_TEXT)
    return archive.read(name)


def terms(key, archive, policy):
    """Only accept expressions allowed by the committed policy or the exact reviewed file bytes."""
    name, version = managed.identity(key)
    spec, = [path for path in archive.namelist() if path.lower().endswith('.nuspec')]
    metadata = ET.fromstring(member(archive, spec)).find('{*}metadata')
    require(metadata.findtext('{*}id').lower() == name.lower() and metadata.findtext('{*}version') == version)
    require(name.lower() != 'deque.axecore.commons')
    license_node, = metadata.findall('{*}license')
    declaration = license_node.text
    if key in policy['reviewedExceptions']:
        review = policy['reviewedExceptions'][key]
        require(license_node.get('type') == 'file' and declaration == review['file'])
        require(hashlib.sha256(member(archive, declaration)).hexdigest() == review['sha256'])
        return {'license': None, 'file': declaration, 'fileSha256': review['sha256'],
                'review': review['disposition'], 'obligation': 'review-file-terms'}
    require(license_node.get('type') == 'expression' and declaration in policy['allowedExpressions'])
    return {'license': declaration, 'obligation': OBLIGATIONS[declaration]}


def nuget(key, digest, policy, cache):
    name, version = managed.identity(key.lower())
    require(name not in ('.', '..'))
    path = cache / name / version / (name + '.' + version + '.nupkg')
    with path.open('rb') as stream:
        require(hashlib.file_digest(stream, 'sha512').hexdigest() == digest)
        stream.seek(0)
        with zipfile.ZipFile(stream) as archive:
            require(len(archive.namelist()) == len(set(archive.namelist())))
            record = terms(key, archive, policy)
            notices = {info.filename: hashlib.sha256(member(archive, info.filename)).hexdigest()
                       for info in archive.infolist() if not info.is_dir() and NOTICE.search(Path(info.filename).name)}
    return {**record, 'archiveSha512': digest, 'archiveNoticeCandidates': notices}


def packages(hosts, policy, cache):
    result = {}
    for role, host in hosts.items():
        for key, item in host['components'].items():
            if item['kind'] != 'nuget':
                continue
            digest = item['archiveSha512']
            if key not in result:
                result[key] = {**nuget(key, digest, policy, cache), 'hosts': []}
            require(result[key]['archiveSha512'] == digest)
            result[key]['hosts'].append(role)
    for item in result.values():
        item['hosts'].sort()
    require(result)
    return result


def ui_sections(text):
    """Require text in each credited section, including the conservative type credits."""
    pattern = re.compile(r'^(' + javascript.NAME + '@' + javascript.VERSION + r') — ([^\n]+)$', re.M)
    entries = list(pattern.finditer(text))
    result = {}
    for i, match in enumerate(entries):
        key, license_name = match.groups()
        end = entries[i+1].start() if i+1 < len(entries) else len(text)
        content = text[match.end():end].strip()
        require(key not in result and license_name == 'MIT')
        require('copyright' in content.lower() and 'Permission is hereby granted' in content)
        result[key] = {'license': license_name, 'textSha256': hashlib.sha256(content.encode()).hexdigest()}
    return result


def browser_notices(source, reports, packages):
    web = reports['browser']
    resources = web['hosts']['bff/' + assets.BFF + '.dll']['resources']
    folder = source / 'src/frontend/IdentityPlatform.Admin.Ui/generated'
    for file in ('notices.txt', 'app.js.LEGAL.txt'):
        require(assets.digest(folder / file) == resources['IdentityPlatform.Admin.Ui.' + file])
    sections = ui_sections((folder / 'notices.txt').read_text())
    ui = {}
    for item in reports['javascript']['projects']['ui']['packages'].values():
        if item['usage'] == 'toolchain':
            continue
        key = item['name'] + '@' + item['version']
        require(key in sections and sections[key]['license'] == item['license'])
        ui[key] = sections[key]
    viewers = web['notices']
    covered = {}
    for record in viewers['packages']:
        require(record['sections'] and record['chosenLicense'] in OBLIGATIONS)
        identity = record['type'] + ':' + record['name'] + '@' + record['version']
        require(identity not in covered)
        covered[identity] = record['chosenLicense']
        if record['type'] == 'nuget':
            require(packages[record['name'] + '/' + record['version']]['license'] == record['chosenLicense'])
    require(ui and viewers['packages'])
    return {'ui': ui, 'viewerPackages': covered, 'viewerNoticeSha256': viewers['sha256'],
            'uiNoticeSha256': resources['IdentityPlatform.Admin.Ui.notices.txt']}


def inventory(reports):
    managed_report = reports['managed']
    revision = managed_report['revision']
    require(re.fullmatch('[0-9a-f]{40}', revision))
    require(all(reports[key]['revision'] == revision for key in ('browser', 'javascript', 'system')))
    require(all(reports[key]['release'] == managed_report['release'] for key in ('browser', 'system')))
    cache = Path(os.environ.get('NUGET_PACKAGES', str(Path.home() / '.nuget/packages')))
    with TemporaryDirectory() as temp:
        source = Path(temp)
        policy = 'eng/license-policy.json'
        publish.snapshot(source, revision, (policy, 'src/frontend/IdentityPlatform.Admin.Ui/generated'))
        items = packages(managed_report['hosts'], read(source / policy), cache)
        web = browser_notices(source, reports, items)
    system = reports['system']['system']
    documents = {name: system['files'][name]['sha256'] for name in ('LICENSE.txt', 'ThirdPartyNotices.txt')}
    return {'schema': 1, 'revision': revision, 'release': managed_report['release'], 'nuget': items,
            'browser': web, 'runtimeDocuments': documents, 'osPackagesPending': sorted(system['packages']),
            'redistribution': 'unassessed', 'obligations': OBLIGATIONS}


def validate(reports):
    """Require coverage of the same reviewed UI, viewers, runtime and package records in the bill."""
    data = reports['licenses']
    require(data['obligations'] == OBLIGATIONS)
    for record in data['nuget'].values():
        if record['license'] is None:
            require(record['obligation'] == 'review-file-terms' and record['review'] and record['file'])
            require(re.fullmatch('[a-f0-9]{64}', record['fileSha256']))
        else:
            require(record['license'] in OBLIGATIONS and record['obligation'] == OBLIGATIONS[record['license']])
    system = reports['system']['system']
    require(data['runtimeDocuments'] == {n: system['files'][n]['sha256']
                                         for n in ('LICENSE.txt', 'ThirdPartyNotices.txt')})
    web = data['browser']
    notices = reports['browser']['notices']
    require(web['viewerNoticeSha256'] == notices['sha256'])
    require(web['viewerPackages'] == {r['type'] + ':' + r['name'] + '@' + r['version']: r['chosenLicense']
                                      for r in notices['packages']})
    bff = reports['browser']['hosts']['bff/' + assets.BFF + '.dll']['resources']
    require(web['uiNoticeSha256'] == bff['IdentityPlatform.Admin.Ui.notices.txt'])
    ui = reports['javascript']['projects']['ui']['packages']
    require({key: item['license'] for key, item in web['ui'].items()} ==
            {item['name'] + '@' + item['version']: item['license'] for item in ui.values()
             if item['usage'] != 'toolchain'})
