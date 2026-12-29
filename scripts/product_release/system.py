"""Read the common runtime and Ubuntu package database without starting an image or extracting its files."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shlex
import tarfile
from tempfile import TemporaryFile

from .contents import read, require, unique

OS = '/usr/lib/os-release'
STATUS = '/var/lib/dpkg/status'
DOTNET = '/usr/share/dotnet'
MAX_METADATA = 2 * 1024 * 1024
MAX_FRAMEWORK = 256 * 1024 * 1024
MAX_ENTRIES = 1024
TAR_OVERHEAD = 4 * 1024 * 1024
PROOF = Path(__file__).with_name('aspnet-inventory.json')


def regular(item):
    require(item.type in (tarfile.REGTYPE, tarfile.AREGTYPE) and not item.issparse())
    require(item.uid == item.gid == 0 and item.mode in (0o644, 0o755) and item.size > 0)


def metadata(stream, name):
    with tarfile.open(fileobj=stream, mode='r|') as archive:
        item = archive.next()
        require(item and item.name == name and item.size <= MAX_METADATA)
        regular(item)
        with archive.extractfile(item) as file:
            data = file.read()
        require(len(data) == item.size and archive.next() is None)
        return data


def distribution(data, pin):
    values = unique([line.split('=', 1) for line in data.decode().splitlines() if line and not line.startswith('#')])
    os_id, version, code = [shlex.split(values[key]) for key in ('ID', 'VERSION_ID', 'VERSION_CODENAME')]
    require(os_id == ['ubuntu'] and code == ['noble'])
    require(version == [pin['labels']['org.opencontainers.image.version']])
    return {'name': os_id[0], 'version': version[0], 'codename': code[0]}


def fields_of(paragraph):
    required = {'Package', 'Version', 'Architecture', 'Status'}
    fields = {}
    last = None
    for line in paragraph.splitlines():
        if line.startswith((' ', '\t')):
            require(last and last not in required)
            continue
        last, sep, value = line.partition(':')
        require(sep and last and last not in fields)
        fields[last] = value.lstrip()
    require(required <= fields.keys())
    return fields


def packages(data):
    result = {}
    for paragraph in data.decode().rstrip('\n').split('\n\n'):
        fields = fields_of(paragraph)
        name, version, arch = fields['Package'], fields['Version'], fields['Architecture']
        require(fields['Status'] == 'install ok installed' and arch in ('amd64', 'all'))
        require(re.fullmatch('[a-z0-9][a-z0-9+.-]+', name) and name not in result)
        require(re.fullmatch(r'(?:[0-9]+:)?[0-9][A-Za-z0-9.+~-]*', version))
        result[name] = {'version': version, 'architecture': arch}
    require(result)
    return result


def runtime(stream):
    files, seen, total = {}, set(), 0
    with tarfile.open(fileobj=stream, mode='r|') as archive:
        for item in archive:
            path = PurePosixPath(item.name)
            require(path.parts[:1] == ('dotnet',) and '..' not in path.parts and path.as_posix() == item.name)
            require(item.name not in seen and len(seen) < MAX_ENTRIES)
            seen.add(item.name)
            if item.isdir():
                require(item.uid == item.gid == 0 and item.mode == 0o755 and item.size == 0)
                continue
            regular(item)
            total += item.size
            require(total <= MAX_FRAMEWORK)
            with archive.extractfile(item) as content:
                files[path.relative_to('dotnet').as_posix()] = {
                    'sha256': hashlib.file_digest(content, 'sha256').hexdigest(), 'mode': item.mode}
    require({'dotnet', 'LICENSE.txt', 'ThirdPartyNotices.txt'} <= files.keys())
    return files


def collect(command, container, pin):
    """Read only fixed locations in the already selected, never-started container."""
    def inspect(path, parse):
        with TemporaryFile() as stream:
            limit = MAX_FRAMEWORK if path == DOTNET else MAX_METADATA
            command('cp', '--archive', container + ':' + path, '-', stdout=stream, cap=limit + TAR_OVERHEAD)
            stream.seek(0)
            return parse(stream)

    release = inspect(OS, lambda stream: metadata(stream, 'os-release'))
    status = inspect(STATUS, lambda stream: metadata(stream, 'status'))
    files = inspect(DOTNET, runtime)
    env = unique([line.split('=', 1) for line in pin['environment']])
    frameworks = {'Microsoft.NETCore.App': env['DOTNET_VERSION'], 'Microsoft.AspNetCore.App': env['ASPNET_VERSION']}
    for name, version in frameworks.items():
        require(f'shared/{name}/{version}/{name}.deps.json' in files)
    require('host/fxr/' + env['DOTNET_VERSION'] + '/libhostfxr.so' in files)
    return {'os': distribution(release, pin), 'packages': packages(status), 'frameworks': frameworks,
            'osReleaseSha256': hashlib.sha256(release).hexdigest(),
            'dpkgStatusSha256': hashlib.sha256(status).hexdigest(), 'files': files}


def fingerprints(data, pin):
    encoded = json.dumps(data['files'], sort_keys=True, separators=(',', ':')).encode()
    return {'base': pin['base'], 'platform': pin['platform'], 'osReleaseSha256': data['osReleaseSha256'],
            'dpkgStatusSha256': data['dpkgStatusSha256'], 'runtimeFilesSha256': hashlib.sha256(encoded).hexdigest()}


def verify(command, container, pin):
    try:
        data = collect(command, container, pin)
        require(fingerprints(data, pin) == read(PROOF))
        return data
    except (ValueError, TypeError, LookupError, OSError, tarfile.TarError, OverflowError):
        raise ValueError('Unexpected product image system inventory') from None
