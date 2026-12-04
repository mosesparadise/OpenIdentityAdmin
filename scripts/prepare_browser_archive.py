#!/usr/bin/env python3
"""Select Ubuntu's official archive on disposable CI runners before browser provisioning."""
from pathlib import Path
import platform
import re
import subprocess
from urllib.parse import urlsplit, urlunsplit

REGIONAL = 'azure.archive.ubuntu.com'
OFFICIAL = 'archive.ubuntu.com'
HOSTED_MIRROR = 'mirror+file:/etc/apt/apt-mirrors.txt'
SECURITY = 'security.ubuntu.com'
# Cold signed indexes can take several minutes across concurrent hosted browser jobs.
INDEX_REFRESH_SECONDS = 420
INDEX_CONFIG = 'apt.conf.d/99identity-browser-indexes'
INDEX_SETTINGS = ('Acquire::IndexTargets::deb::Translations::DefaultEnabled "false";\n'
                  'Acquire::IndexTargets::deb::CNF::DefaultEnabled "false";\n')


def targets_archive(value):
    """Recognize direct regional references and the hosted image's exact mirror-list family."""
    return REGIONAL in value.lower() or 'apt-mirrors' in value.lower()


def archive_uri(value, security=False):
    """Replace only the exact Ubuntu archive origin; reject ambiguous matching references."""
    if value == HOSTED_MIRROR:
        return f'https://{SECURITY if security else OFFICIAL}/ubuntu/'
    if not targets_archive(value):
        return value
    uri = urlsplit(value)
    if (uri.scheme not in ('http', 'https') or uri.netloc != REGIONAL or
            uri.path not in ('/ubuntu', '/ubuntu/') or uri.query or uri.fragment):
        raise ValueError('Unexpected regional Ubuntu archive URI')
    return urlunsplit((uri.scheme, OFFICIAL, uri.path, '', ''))


def rewrite(source, deb822):
    """Choose a Canonical archive per stanza, retaining all suite, option and trust declarations."""
    if not deb822:
        return rewrite_declarations(source, False)
    parts = re.split(r'(?m)(^[ \t]*\r?\n)', source)
    for index, stanza in enumerate(parts):
        suites = re.search(r'(?im)^Suites:[ \t]*([^\r\n]*(?:\r?\n[ \t]+[^\r\n]*)*)', stanza)
        security = suites is not None and suites[1].split() == ['noble-security']
        parts[index] = rewrite_declarations(stanza, True, security)
    return ''.join(parts)


def rewrite_declarations(source, deb822, security=False):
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
                    line = re.sub(r'\S+', lambda match: archive_uri(match[0], security), line)
            elif targets_archive(line.split('#', 1)[0]):
                declaration = re.match(r'^(deb(?:-src)?\s+(?:\[[^\]\r\n]+\]\s+)?)(\S+)(\s+.+)$', line)
                if not declaration:
                    raise ValueError('Malformed regional archive declaration')
                suites = declaration[3].split(maxsplit=1)
                if not suites:
                    raise ValueError('Missing Ubuntu archive suite')
                uri = archive_uri(declaration[2], suites[0] == 'noble-security')
                if uri == declaration[2] or targets_archive(declaration[1] + declaration[3]):
                    raise ValueError('Regional archive outside a repository URI')
                line = line[:declaration.start(2)] + uri + line[declaration.end(2):]
        result.append(line)
    return ''.join(result)


def source_changes(root):
    """Validate every source and retain original contents for rollback."""
    paths = sorted([*root.glob('sources.list'), *root.glob('sources.list.d/*.list'),
                    *root.glob('sources.list.d/*.sources')])
    if not paths:
        raise ValueError('Missing Ubuntu repository sources')
    changes = []
    for path in paths:
        if path.is_symlink() or not path.is_file():
            raise ValueError('Unexpected repository source file')
        original = path.read_bytes().decode('utf-8')
        updated = rewrite(original, path.suffix == '.sources')
        if updated != original:
            changes.append((path, original, updated))
    return changes


def prepare(root):
    """Configure both the initial refresh and the subsequent native browser installation."""
    changes = source_changes(root)
    config = root / INDEX_CONFIG
    if config.parent.is_symlink() or not config.parent.is_dir():
        raise ValueError('Unexpected apt configuration directory')
    if config.is_symlink() or (config.exists() and
                               (not config.is_file() or config.read_bytes() != INDEX_SETTINGS.encode())):
        raise ValueError('Conflicting browser apt configuration')
    created = False
    written = []
    try:
        if not config.exists():
            with config.open('x', encoding='ascii') as stream:
                created = True
                stream.write(INDEX_SETTINGS)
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
        if created:
            try:
                config.unlink()
            except OSError as error:
                failure.add_note(f'Could not remove {config}: {error}')
        raise
    print(f'Ubuntu browser provisioning: updated {len(changes)} archive source files.')


def main():
    """Limit this explicit privileged setup command to the pinned Ubuntu runner release."""
    release = platform.freedesktop_os_release()
    if (release.get('ID'), release.get('VERSION_ID')) != ('ubuntu', '24.04'):
        raise ValueError('Browser archive preparation requires Ubuntu 24.04')
    prepare(Path('/etc/apt'))


if __name__ == '__main__':
    main()
