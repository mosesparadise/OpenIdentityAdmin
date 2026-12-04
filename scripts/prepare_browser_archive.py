#!/usr/bin/env python3
"""Select Ubuntu's official archive on disposable CI runners before browser provisioning."""
from datetime import UTC, datetime
from pathlib import Path
import platform
import re
import subprocess
import sys
from urllib.parse import urlsplit, urlunsplit

REGIONAL = 'azure.archive.ubuntu.com'
OFFICIAL = 'archive.ubuntu.com'
HOSTED_MIRROR = 'mirror+file:/etc/apt/apt-mirrors.txt'
SNAPSHOT_URL = 'https://snapshot.ubuntu.com/ubuntu/%Y%m%dT000000Z/'
# Cold signed indexes can take several minutes across concurrent hosted browser jobs.
INDEX_REFRESH_SECONDS = 420
INDEX_CONFIG = 'apt.conf.d/99identity-browser-indexes'
INDEX_SETTINGS = ('Acquire::IndexTargets::deb::Translations::DefaultEnabled "false";\n'
                  'Acquire::IndexTargets::deb::CNF::DefaultEnabled "false";\n')


def targets_archive(value):
    """Recognize direct regional references and the hosted image's exact mirror-list family."""
    return REGIONAL in value.lower() or 'apt-mirrors' in value.lower()


def archive_uri(value, day, hosted=None):
    """Replace only the exact Ubuntu archive origin; reject ambiguous matching references."""
    if value == HOSTED_MIRROR:
        return hosted or day.strftime(SNAPSHOT_URL)
    if not targets_archive(value):
        return value
    uri = urlsplit(value)
    if (uri.scheme not in ('http', 'https') or uri.netloc != REGIONAL or
            uri.path not in ('/ubuntu', '/ubuntu/') or uri.query or uri.fragment):
        raise ValueError('Unexpected regional Ubuntu archive URI')
    return urlunsplit((uri.scheme, OFFICIAL, uri.path, '', ''))


def rewrite(source, deb822, day, hosted=None):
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
                    line = re.sub(r'\S+', lambda match: archive_uri(match[0], day, hosted), line)
            elif targets_archive(line.split('#', 1)[0]):
                declaration = re.match(r'^(deb(?:-src)?\s+(?:\[[^\]\r\n]+\]\s+)?)(\S+)(\s+.+)$', line)
                if not declaration:
                    raise ValueError('Malformed regional archive declaration')
                uri = archive_uri(declaration[2], day, hosted)
                if uri == declaration[2] or targets_archive(declaration[1] + declaration[3]):
                    raise ValueError('Regional archive outside a repository URI')
                line = line[:declaration.start(2)] + uri + line[declaration.end(2):]
        result.append(line)
    return ''.join(result)


def source_changes(root, day):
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
        updated = rewrite(original, path.suffix == '.sources', day)
        if updated != original:
            changes.append((path, original, updated))
    return changes


def canonical_sources(original, deb822, day):
    """Retain suites, signing options and unrelated sources when substituting the exact hosted selector."""
    if deb822:
        parts = re.split(r'(?m)(^[ \t]*\r?\n)', original)
    else:
        parts = original.splitlines(keepends=True)
    for index, part in enumerate(parts):
        if HOSTED_MIRROR not in part:
            parts[index] = rewrite(part, deb822, day)
            continue
        if deb822:
            suites = re.search(r'(?im)^Suites:[ \t]*([^\r\n]*(?:\r?\n[ \t]+[^\r\n]*)*)', part)
        else:
            suites = re.match(r'^deb(?:-src)?\s+(?:\[[^\]\r\n]+\]\s+)?\S+\s+(\S+)', part)
        security = suites is not None and suites[1].split() == ['noble-security']
        host = 'security.ubuntu.com' if security else OFFICIAL
        parts[index] = rewrite(part, deb822, day, f'https://{host}/ubuntu/')
    return ''.join(parts)


def snapshot_server_errors(diagnostic, day):
    """Accept only dated Ubuntu snapshot server errors; let apt's trust, timeout and other errors fail."""
    origin = re.escape(day.strftime(SNAPSHOT_URL) + 'dists/')
    summary = 'E: Some index files failed to download. They have been ignored, or old ones used instead.'
    issues = [line for line in (diagnostic or '').splitlines() if line.startswith(('E:', 'W:')) and line != summary]
    return bool(issues) and all(re.fullmatch(r'E: Failed to fetch ' + origin + r'\S+\s+(?:500|502|503)\s+.+', line)
                                for line in issues)


def refresh_indexes(changes, day):
    """Try the normal signed snapshot first; only recognized upstream failures permit one signed archive refresh."""
    command = ['apt-get', '--error-on=any', 'update']
    if any(HOSTED_MIRROR in original and day.strftime(SNAPSHOT_URL) in updated for _, original, updated in changes):
        try:
            result = subprocess.run(command, check=True, timeout=INDEX_REFRESH_SECONDS, stderr=subprocess.PIPE, text=True)
        except subprocess.CalledProcessError as error:
            if error.stderr:
                print(error.stderr, end='', file=sys.stderr)
            if error.returncode != 100 or not snapshot_server_errors(error.stderr, day):
                raise
            for path, original, _ in changes:
                path.write_bytes(canonical_sources(original, path.suffix == '.sources', day).encode('utf-8'))
            print('Ubuntu snapshot returned server errors. Refreshing the signed Canonical archives.', flush=True)
        else:
            if result.stderr:
                print(result.stderr, end='', file=sys.stderr)
            return
    subprocess.run(command, check=True, timeout=INDEX_REFRESH_SECONDS)


def prepare(root):
    """Configure both the initial refresh and the subsequent native browser installation."""
    day = datetime.now(UTC).date()
    changes = source_changes(root, day)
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
            refresh_indexes(changes, day)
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
