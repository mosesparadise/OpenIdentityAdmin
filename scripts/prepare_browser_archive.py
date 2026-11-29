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
MIRROR_FILE = 'identity-browser-mirrors.txt'
BROWSER_MIRROR = 'mirror+file:/etc/apt/' + MIRROR_FILE
# Keep the runner’s preferred Ubuntu origin and fail over to an independently hosted copy of the signed archive.
MIRRORS = ('https://archive.ubuntu.com/ubuntu/\tpriority:1\n'
           'https://mirrors.edge.kernel.org/ubuntu/\tpriority:2\n'
           'https://security.ubuntu.com/ubuntu/\tpriority:3\n')
REFRESH = ['apt-get', '--error-on=any', '-o', 'Acquire::Retries=0',
           '-o', 'Acquire::https::Timeout=8', 'update']


def targets_archive(value):
    """Recognize direct regional references and the hosted image's exact mirror-list family."""
    return any(term in value.lower() for term in (REGIONAL, 'apt-mirrors', 'identity-browser-mirrors'))


def archive_uri(value):
    """Replace only the exact Ubuntu archive origin; reject ambiguous matching references."""
    if value in (HOSTED_MIRROR, BROWSER_MIRROR):
        return BROWSER_MIRROR
    if not targets_archive(value):
        return value
    uri = urlsplit(value)
    if (uri.scheme not in ('http', 'https') or uri.netloc != REGIONAL or
            uri.path not in ('/ubuntu', '/ubuntu/') or uri.query or uri.fragment):
        raise ValueError('Unexpected regional Ubuntu archive URI')
    return urlunsplit((uri.scheme, OFFICIAL, uri.path, '', ''))


def rewrite(source, deb822, selected=None):
    """Preserve every byte except validated URI tokens in non-comment repository declarations."""
    def replace_uri(value):
        uri = archive_uri(value)
        if selected is not None and uri == BROWSER_MIRROR:
            selected.add(uri)
        return uri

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
                    line = re.sub(r'\S+', lambda match: replace_uri(match[0]), line)
            elif targets_archive(line.split('#', 1)[0]):
                declaration = re.match(r'^(deb(?:-src)?\s+(?:\[[^\]\r\n]+\]\s+)?)(\S+)(\s+.+)$', line)
                if not declaration:
                    raise ValueError('Malformed regional archive declaration')
                uri = replace_uri(declaration[2])
                if (uri == declaration[2] and uri != BROWSER_MIRROR) or targets_archive(declaration[1] + declaration[3]):
                    raise ValueError('Regional archive outside a repository URI')
                line = line[:declaration.start(2)] + uri + line[declaration.end(2):]
        result.append(line)
    return ''.join(result)


def prepare(root):
    """Validate all sources before writing; refresh signed indexes once after any replacement."""
    paths = sorted([*root.glob('sources.list'), *root.glob('sources.list.d/*.list'),
                    *root.glob('sources.list.d/*.sources')])
    if not paths:
        raise ValueError('Missing Ubuntu repository sources')
    changes = []
    selected = set()
    for path in paths:
        if path.is_symlink() or not path.is_file():
            raise ValueError('Unexpected repository source file')
        original = path.read_bytes().decode('utf-8')
        updated = rewrite(original, path.suffix == '.sources', selected)
        if updated != original:
            changes.append((path, original, updated))
    if BROWSER_MIRROR in selected:
        path = root / MIRROR_FILE
        if path.is_symlink() or (path.exists() and not path.is_file()):
            raise ValueError('Unexpected browser mirror file')
        previous = path.read_bytes().decode('utf-8') if path.exists() else None
        if previous != MIRRORS:
            changes.insert(0, (path, previous, MIRRORS))
    written = []
    try:
        for path, original, updated in changes:
            written.append((path, original))
            path.write_bytes(updated.encode('utf-8'))
            if original is None:
                path.chmod(0o644)  # The unprivileged APT downloader reads the public mirror list.
        if changes:
            subprocess.run(REFRESH, check=True, timeout=120)
    except (OSError, subprocess.SubprocessError):
        for path, original in reversed(written):
            if original is None:
                path.unlink(missing_ok=True)
            else:
                path.write_bytes(original.encode('utf-8'))
        raise
    print(f'Ubuntu browser provisioning: {len(changes)} archive configuration files updated.')


def main():
    """Limit this explicit privileged setup command to the pinned Ubuntu runner release."""
    release = platform.freedesktop_os_release()
    if (release.get('ID'), release.get('VERSION_ID')) != ('ubuntu', '24.04'):
        raise ValueError('Browser archive preparation requires Ubuntu 24.04')
    prepare(Path('/etc/apt'))


if __name__ == '__main__':
    main()
