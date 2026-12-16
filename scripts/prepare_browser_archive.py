#!/usr/bin/env python3
"""Select Ubuntu's official archive on disposable CI runners before browser provisioning."""
from pathlib import Path
import os
import platform
import re
import stat
import subprocess
from urllib.parse import urlsplit, urlunsplit

REGIONAL = 'azure.archive.ubuntu.com'
OFFICIAL = 'archive.ubuntu.com'
HOSTED_MIRROR = 'mirror+file:/etc/apt/apt-mirrors.txt'
MIRROR_FILE = 'identity-browser-mirrors.txt'
MIRROR_URI = 'mirror+file:/etc/apt/' + MIRROR_FILE
# APT distributes package requests across the two first-priority archives and verifies their signed digests.
MIRRORS = ('https://azure.archive.ubuntu.com/ubuntu/\tpriority:1\n'
           'https://archive.ubuntu.com/ubuntu/\tpriority:1\n'
           'https://security.ubuntu.com/ubuntu/\tpriority:3\n')
# Cold signed indexes can take several minutes across concurrent hosted browser jobs.
INDEX_REFRESH_SECONDS = 420
UBUNTU_SOURCES = 'sources.list.d/ubuntu.sources'
# Use the same signed Ubuntu suites for the initial refresh and Playwright's own apt commands.
BROWSER_SOURCES = ('Dir::Etc::sourcelist "sources.list.d/ubuntu.sources";\n'
                   'Dir::Etc::sourceparts "-";\n')
INDEX_CONFIG = 'apt.conf.d/99identity-browser-indexes'
INDEX_SETTINGS = ('Acquire::IndexTargets::deb::Translations::DefaultEnabled "false";\n'
                  'Acquire::IndexTargets::deb::CNF::DefaultEnabled "false";\n')


def targets_archive(value):
    """Recognize direct regional references and the hosted image's exact mirror-list family."""
    return REGIONAL in value.lower() or 'apt-mirrors' in value.lower()


def archive_uri(value):
    """Replace only the exact Ubuntu archive origin; reject ambiguous matching references."""
    if value == HOSTED_MIRROR:
        return MIRROR_URI
    if not targets_archive(value):
        return value
    uri = urlsplit(value)
    if (uri.scheme not in ('http', 'https') or uri.netloc != REGIONAL or
            uri.path not in ('/ubuntu', '/ubuntu/') or uri.query or uri.fragment):
        raise ValueError('Unexpected regional Ubuntu archive URI')
    return urlunsplit((uri.scheme, OFFICIAL, uri.path, '', ''))


def rewrite(source, deb822):
    """Preserve every byte except validated URI tokens in non-comment repository declarations."""
    result, field = [], None
    for line in source.splitlines(keepends=True):
        if not line.strip():
            field = None
        elif not line.lstrip().startswith('#'):
            if deb822:
                declaration = re.match(r'^([^\s:]+):', line)
                if declaration:
                    field = declaration[1].lower()
                elif not line[0].isspace():
                    field = None
                if targets_archive(line):
                    if field != 'uris':
                        raise ValueError('Regional archive outside a URIs field')
                    line = re.sub(r'\S+', lambda match: archive_uri(match[0]), line)
            elif targets_archive(line.split('#', 1)[0]):
                declaration = re.match(r'^(deb(?:-src)?\s+(?:\[[^\]\r\n]+\]\s+)?)(\S+)(\s+.+)$', line)
                if not declaration:
                    raise ValueError('Malformed regional archive declaration')
                suites = declaration[3].split(maxsplit=1)
                if not suites:
                    raise ValueError('Missing Ubuntu archive suite')
                uri = archive_uri(declaration[2])
                if uri == declaration[2] or targets_archive(declaration[1] + declaration[3]):
                    raise ValueError('Regional archive outside a repository URI')
                line = line[:declaration.start(2)] + uri + line[declaration.end(2):]
        result.append(line)
    return ''.join(result)


def complete_hosted_archive(source):
    """Scope apt only for the recognized runner layout with active base, updates and security suites."""
    suites = set()
    for stanza in re.split(r'\n[ \t]*\n', source.replace('\r\n', '\n')):
        lines = [line for line in stanza.splitlines() if line.strip() and not line.lstrip().startswith('#')]
        if not lines:
            continue
        if any(line[0].isspace() or ':' not in line for line in lines):
            return False
        fields = {key.lower(): value.split() for key, value in (line.split(':', 1) for line in lines)}
        if (len(fields) != len(lines) or fields.get('uris') != [MIRROR_URI] or
                fields.get('signed-by') != ['/usr/share/keyrings/ubuntu-archive-keyring.gpg'] or
                'main' not in fields.get('components', ()) or 'universe' not in fields.get('components', ()) or
                fields.keys() & {'trusted', 'allow-insecure', 'allow-weak', 'allow-downgrade-to-insecure'} or
                fields.get('enabled', ['yes']) != ['yes'] or 'deb' not in fields.get('types', ())):
            return False
        suites.update(fields.get('suites', ()))
    return {'noble', 'noble-updates', 'noble-security'} <= suites


def source_changes(root):
    """Validate every source and retain original contents for rollback."""
    paths = sorted([*root.glob('sources.list'), *root.glob('sources.list.d/*.list'),
                    *root.glob('sources.list.d/*.sources')])
    if not paths:
        raise ValueError('Missing Ubuntu repository sources')
    changes = []
    uses_mirrors = False
    ubuntu_only = False
    for path in paths:
        if path.is_symlink() or not path.is_file():
            raise ValueError('Unexpected repository source file')
        original = path.read_bytes().decode('utf-8')
        updated = rewrite(original, path.suffix == '.sources')
        uses_mirrors |= any(MIRROR_URI in line.partition('#')[0].split() for line in updated.splitlines())
        if path == root / UBUNTU_SOURCES:
            ubuntu_only = complete_hosted_archive(updated)
        if updated != original:
            changes.append((path, original, updated))
    return changes, uses_mirrors, ubuntu_only


def prepare(root):
    """Configure both the initial refresh and the subsequent native browser installation."""
    changes, uses_mirrors, ubuntu_only = source_changes(root)
    configs = {root / INDEX_CONFIG: INDEX_SETTINGS + (BROWSER_SOURCES if ubuntu_only else '')}
    if uses_mirrors:
        configs[root / MIRROR_FILE] = MIRRORS
    for path, content in configs.items():
        if path.parent.is_symlink() or not path.parent.is_dir() or path.is_symlink() or (
                path.exists() and (not path.is_file() or path.read_bytes() != content.encode())):
            raise ValueError('Conflicting browser apt configuration')
        if path.name == MIRROR_FILE and path.exists():
            metadata = path.stat()
            if stat.S_IMODE(metadata.st_mode) != 0o644 or metadata.st_uid != os.geteuid():
                raise ValueError('Unexpected browser mirror-list ownership or permissions')
    created, written = [], []
    try:
        for path, content in configs.items():
            if not path.exists():
                with path.open('x', encoding='ascii') as stream:
                    created.append(path)
                    stream.write(content)
                path.chmod(0o644)
        for path, original, updated in changes:
            written.append((path, original))
            path.write_bytes(updated.encode('utf-8'))
        if changes or created:
            subprocess.run(['apt-get', '--error-on=any', 'update'], check=True, timeout=INDEX_REFRESH_SECONDS)
    except (OSError, subprocess.SubprocessError) as failure:
        for path, original in reversed(written):
            try:
                path.write_bytes(original.encode('utf-8'))
            except OSError as error:
                failure.add_note(f'Could not restore {path}: {error}')
        for path in reversed(created):
            try:
                path.unlink()
            except OSError as error:
                failure.add_note(f'Could not remove {path}: {error}')
        raise
    print(f'Ubuntu browser provisioning: updated {len(changes)} archive source files. Ubuntu only: {ubuntu_only}.')


def main():
    """Limit this explicit privileged setup command to the pinned Ubuntu runner release."""
    release = platform.freedesktop_os_release()
    if (release.get('ID'), release.get('VERSION_ID')) != ('ubuntu', '24.04'):
        raise ValueError('Browser archive preparation requires Ubuntu 24.04')
    prepare(Path('/etc/apt'))


if __name__ == '__main__':
    main()
