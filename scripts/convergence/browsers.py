"""Review native browser partitions and the A-009 deferrals without assuming a run."""
from collections import defaultdict
import json
from pathlib import Path
import sys

from . import providers

if __package__ == 'convergence':
    import administrator_group_selection as groups
    import browser_deferrals as deferrals
    import browser_matrix as plan
    import check_coverage_inputs as coverage
    import test_selection as selection
else:
    from .. import administrator_group_selection as groups
    from .. import browser_deferrals as deferrals
    from .. import browser_matrix as plan
    from .. import check_coverage_inputs as coverage
    from .. import test_selection as selection

require = providers.require
PROJECT = 'IdentityPlatform.Administrator.Tests'
APPHOST = {'SampleChromium': ('chromium', 2), 'SampleWebKit': ('webkit', 2), 'LocalDemo': ('chromium', 3)}
RELEASE = ('chromium', 'firefox', 'webkit')
CERTIFICATE = ('IdentityPlatform.Issuer.Tests.Features.Browser.LoginBrowserTests.'
               'Given_ExplicitBrowserTrust_When_UnrelatedCertificateIsPresented_Then_CertificateValidationRejectsIt')


def administrator(matrix, inventory):
    """Use portable names as local keys only. No discovered UID or execution is asserted."""
    providers.counterparts(PROJECT, inventory)
    records = [{'uid': name, 'displayName': name, **meta} for name, meta in inventory['metadata'].items()]
    cases = selection.catalogue(json.dumps({'schemaVersion': 1, 'tests': records}), project='Administrator')
    mapped = defaultdict(list)
    definitions = matrix['browser_protection_groups']
    protection = {key: {} for key in providers.native.PROVIDERS}
    for name, case in cases.items():
        if not case[2]:
            continue
        provider, story = case[1], case[4]
        group = ''
        if story == 'BrowserProtection':
            kind = inventory['metadata'][name]['type']['typeName']
            matches = [key for key, row in definitions.items() if kind in row['classes']]
            require(len(matches) == 1, 'unassigned browser protection class')
            group = matches[0]
            protection[provider].setdefault(group, {})[name] = case
        mapped[provider, story, group].append(name)
    for provider in providers.native.PROVIDERS:
        groups.require_group_selections(cases, protection[provider], provider, 'BrowserProtection', matrix, inventory)
        for story, group, count in groups.browser_execution_invocations(matrix, provider):
            require(len(mapped[provider, story, group or '']) == count, 'administrator journey count')
    return mapped


def profile(matrix, contracts, cells):
    require(plan.ENGINES == ('chromium', 'webkit') and tuple(contracts['browsers']) == RELEASE == deferrals.ENGINES,
            'browser release profile')
    require(plan.CONTRACT_PARTITIONS == ('core', *plan.ENGINES), 'contract browser partitions')
    require(deferrals.CERTIFICATE_METHOD == CERTIFICATE, 'unreviewed certificate deferral')
    require(matrix['browser'] == {'Issuer': 30, 'Administrator': 93} and contracts['browser'] == 7,
            'browser inventory changed')
    require(all(type(n) is int for n in [*matrix['browser'].values(), contracts['browser']]), 'browser count type')
    labels = set(coverage.browser_labels(cells))
    samples = {name for name in matrix['apphost_native_groups'] if name.startswith(('Sample', 'LocalDemo'))}
    require(samples == set(APPHOST), 'unreviewed AppHost browser group')
    for group, (_, expected) in APPHOST.items():
        counts = matrix['apphost_native_groups'][group]
        require(counts == {provider: expected for provider in providers.native.PROVIDERS} and
                all(type(n) is int for n in counts.values()), 'AppHost journey counts')
        labels.update(provider + '-apphost-' + group.lower() for provider in counts)
    labels.update('contracts-' + engine for engine in plan.ENGINES)
    inputs = {path.name.removesuffix('.cobertura.xml') for path in coverage.expected_inputs(Path('.'), cells)}
    require(labels <= inputs, 'missing browser coverage input')
    return labels


def journey(label, provider, engine, count, names=None, excluded=None):
    deferred = count if engine == 'firefox' else len(excluded or [])
    return {'label': label, 'provider': provider, 'browser': engine, 'required_now': count - deferred,
            'deferred': deferred, 'declared_total': count, 'cases': names, 'certificate_deferrals': excluded or []}


def journeys(matrix, contracts, cells, mapped):
    for cell in cells['include']:
        engine, provider = cell['browser'], cell['provider']
        label = cell['label']
        if cell['partition'] == 'standard':
            excluded = [CERTIFICATE + '(provider: "' + provider + '")'] if engine == 'webkit' else []
            yield journey(label, provider, engine, matrix['browser']['Issuer'], excluded=excluded)
        else:
            cases = mapped[provider, cell['browser_story'], cell['browser_protection_group']]
            yield journey(label, provider, engine, len(cases), sorted(cases))
    for engine in RELEASE:
        yield journey('contracts-' + engine, None, engine, contracts['browser'])
    for provider in providers.native.PROVIDERS:
        for group, (engine, _) in APPHOST.items():
            yield journey(provider + '-apphost-' + group.lower(), provider, engine,
                          matrix['apphost_native_groups'][group][provider])


def report(root=providers.requirements.register.ROOT):
    def read(file):
        return json.loads((root / 'eng' / file).read_bytes(), object_pairs_hook=providers.native.unique_object)
    matrix, contracts = read('test-matrix.json'), read('contract-test-matrix.json')
    cells = plan.select()
    required = profile(matrix, contracts, cells)
    inventory = providers.native.load_inventory(root / 'eng' / providers.traceability.MATRICES[PROJECT])
    mapped = administrator(matrix, inventory)
    rows = list(journeys(matrix, contracts, cells, mapped))
    # Derive deferred Firefox obligations from one full provider partition. No sample Firefox group is defined.
    for row in list(rows):
        if row['browser'] == 'chromium' and row['provider'] and '-apphost-' not in row['label']:
            label = row['label'].replace('-chromium', '-firefox')
            rows.append(journey(label, row['provider'], 'firefox', row['declared_total'], row['cases']))
    require(len(rows) == len({row['label'] for row in rows}), 'duplicate browser journey')
    require(required == {row['label'] for row in rows if row['required_now']}, 'browser coverage mismatch')
    return {'journeys': rows, 'counts': {key: sum(row[key] for row in rows)
            for key in ('required_now', 'deferred', 'declared_total')}, 'release_gaps': {'sample_firefox': 'no_declared_group'},
            'observations': 0, 'release_approval': False}


def main():
    try:
        result = report()
    except (OSError, ValueError, TypeError, KeyError) as error:
        print(f'Invalid browser convergence: {error}', file=sys.stderr)
        return 1
    print(json.dumps(result, sort_keys=True))
    return 0


if __name__ == '__main__':
    sys.exit(main())
