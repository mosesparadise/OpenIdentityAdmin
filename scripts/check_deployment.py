"""Reconcile private external component records for one deployment with independent release inputs."""
import hashlib
import json
from pathlib import Path
import re
import sys

from assurance import private
from product_release import external
from product_release.contents import require

PLACEHOLDERS = {'unknown', 'missing', 'latest', 'unspecified', 'n-a', 'na', 'none', 'tbd'}
DATABASE_VERSION = {'PostgreSql': r'[1-9][0-9]*\.[0-9]+', 'SqlServer': r'[1-9][0-9]*(?:\.[0-9]+){3}'}


def product_version(name, entry):
    product = private.identity(entry['product'])
    version = entry['version']
    require(product not in PLACEHOLDERS and version not in PLACEHOLDERS)
    require(isinstance(version, str) and re.fullmatch('[a-z0-9][a-z0-9_.+-]{0,95}', version))
    if name in external.stores.STORES:
        require(product == entry['provider'].lower())
        require(re.fullmatch(DATABASE_VERSION[entry['provider']] + r'(?:\+[a-z0-9][a-z0-9.-]*)?', version))


def observed(folder, profile, name, digest):
    data = private.read_bytes(folder / (name + '.evidence'))
    require(hashlib.sha256(data).hexdigest() == private.hexadecimal(digest))
    entry = private.decode(data)
    private.exact(entry, 'revision release provider configuration component state product version source')
    require(all(entry[key] == profile[key] for key in ('revision', 'release', 'provider', 'configuration')))
    require(entry['component'] == name)
    require(entry['state'] in ('present', 'disabled'))
    if entry['state'] == 'disabled':
        require(name in external.CONDITIONAL and entry['product'] is entry['version'] is None)
    else:
        product_version(name, entry)
    source = private.digest(folder / (name + '.source'), private.LIMIT)
    require(source == private.hexadecimal(entry['source']))
    return entry['state']


def check(path, revision, release, profile_digest):
    data = private.read_bytes(path)
    require(hashlib.sha256(data).hexdigest() == private.hexadecimal(profile_digest))
    profile = private.decode(data)
    private.exact(profile, 'schema revision release provider configuration components')
    private.hexadecimal(profile['configuration'])
    require(type(profile['schema']) is int and profile['schema'] == 1)
    require(profile['revision'] == private.hexadecimal(revision, 40))
    require(profile['release'] == private.hexadecimal(release))
    provider = profile['provider']
    require(provider in external.stores.PORTS)
    components = profile['components']
    private.exact(components, ' '.join(external.ROLES))
    missing, disabled = [], []
    for name in external.ROLES:
        entry = components[name]
        if entry is None:
            missing.append(name)
            continue
        if observed(Path(path).parent, profile, name, entry) == 'disabled':
            disabled.append(name)
    return {'provider': provider, 'present': len(components) - len(missing) - len(disabled),
            'disabled': sorted(disabled), 'blockers': sorted(missing), 'manualReviewRequired': True,
            'reviewFR07': 'recovery-mail' in disabled}


def main(args):
    try:
        require(len(args) == 4)
        result = check(*args)
    except private.ERRORS:
        print('Invalid or unavailable deployment evidence.', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 2 if result['blockers'] else 0


if __name__ == '__main__':
    raise SystemExit(main(sys.argv[1:]))
