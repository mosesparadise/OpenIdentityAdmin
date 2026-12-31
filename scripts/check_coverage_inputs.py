#!/usr/bin/env python3
"""Coverage percentages cannot substitute for evidence from every selected matrix cell."""
import json
from pathlib import Path
import sys
if __package__:
    from .browser_matrix import ENGINES, CONTRACT_PARTITIONS
else:
    from browser_matrix import ENGINES, CONTRACT_PARTITIONS


def browser_labels(matrix):
    """Reject incomplete or relabelled browser obligations before inspecting any coverage file."""
    cells = matrix.get('include')
    if not isinstance(cells, list) or not cells:
        raise ValueError('Missing browser coverage obligations')
    expected_keys = {'provider', 'browser', 'partition', 'label', 'browser_story', 'browser_protection_group'}
    if any(not isinstance(cell, dict) or set(cell) != expected_keys for cell in cells):
        raise ValueError('Unexpected browser coverage cell shape')
    engines = {cell['browser'] for cell in cells}
    if engines != set(ENGINES):
        raise ValueError('Unreviewed browser coverage engine set')
    expected = {(provider, engine, partition, story, group) for provider in ('PostgreSql', 'SqlServer')
                for engine in engines for partition in ('standard', 'administrator')
                for story in (('Accounts', 'Security', 'BrowserSessions', 'BrowserLogin', 'BrowserProtection', 'ApplicationEditor', 'ApplicationAuthority', 'ApplicationLifecycle', 'ManagedConsent') if partition == 'administrator' else ('',))
                for group in (('Sessions', 'Applications', 'Retirement') if story == 'BrowserProtection' else ('',))}
    actual = [(cell['provider'], cell['browser'], cell['partition'], cell['browser_story'], cell['browser_protection_group']) for cell in cells]
    if len(actual) != len(expected) or set(actual) != expected:
        raise ValueError('Browser coverage provider/partition obligations are incomplete')
    for cell in cells:
        label = ('administrator-' if cell['partition'] == 'administrator' else '') + cell['provider'] + '-' + cell['browser'] + ('-' + cell['browser_story'].lower() if cell['browser_story'] else '')
        label += '-' + cell['browser_protection_group'].lower() if cell['browser_protection_group'] else ''
        if cell['label'] != label:
            raise ValueError('Browser coverage label does not match its obligation')
    return [cell['label'] for cell in cells]


def expected_inputs(root, matrix):
    """Name every independent execution report, including both issuer groups on both providers."""
    labels = ['PostgreSql-apphost-samplechromium', 'SqlServer-apphost-samplechromium', 'PostgreSql-apphost-samplewebkit', 'SqlServer-apphost-samplewebkit', 'administrator-PostgreSql-catalogue', 'administrator-SqlServer-catalogue', 'administrator-PostgreSql-applicationgrants', 'administrator-SqlServer-applicationgrants', 'administrator-PostgreSql-managedapplications-admission', 'administrator-PostgreSql-managedapplications-issuance', 'administrator-PostgreSql-managedapplications-disclosure', 'administrator-PostgreSql-managedapplications-consent', 'administrator-SqlServer-managedapplications-admission', 'administrator-SqlServer-managedapplications-issuance', 'administrator-SqlServer-managedapplications-disclosure', 'administrator-SqlServer-managedapplications-consent', 'administrator-PostgreSql-applications-registration', 'administrator-PostgreSql-applications-retirement', 'administrator-SqlServer-applications-registration', 'administrator-SqlServer-applications-retirement', 'administrator-PostgreSql-sessionrefresh', 'administrator-SqlServer-sessionrefresh', 'PostgreSql-apphost-localdemo', 'SqlServer-apphost-localdemo', 'PostgreSql-apphost-foundation', 'SqlServer-apphost-foundation', 'PostgreSql-apphost-bffsessions', 'SqlServer-apphost-bffsessions', 'administrator-PostgreSql-browsersessions-foundations', 'administrator-PostgreSql-browsersessions-product', 'administrator-PostgreSql-browsersessions-signin', 'administrator-PostgreSql-browsersessions-lifecycle', 'administrator-SqlServer-browsersessions-foundations', 'administrator-SqlServer-browsersessions-product', 'administrator-SqlServer-browsersessions-signin', 'administrator-SqlServer-browsersessions-lifecycle', 'administrator-PostgreSql-protocoladmission-admission', 'administrator-PostgreSql-protocoladmission-replay', 'administrator-SqlServer-protocoladmission-admission', 'administrator-SqlServer-protocoladmission-replay', 'issuer-PostgreSql-flows', 'issuer-SqlServer-flows', 'issuer-PostgreSql-boundaries', 'issuer-SqlServer-boundaries', 'administrator-PostgreSql-recovery', 'administrator-SqlServer-recovery', 'administrator-PostgreSql-security', 'administrator-SqlServer-security', 'administrator-PostgreSql-accounts-authentication', 'administrator-PostgreSql-accounts-administration', 'administrator-SqlServer-accounts-authentication', 'administrator-SqlServer-accounts-administration', 'administrator-PostgreSql-ceremonies', 'administrator-SqlServer-ceremonies', 'administrator-PostgreSql-bootstrap', 'administrator-SqlServer-bootstrap', 'administrator-PostgreSql-factors', 'administrator-SqlServer-factors', 'administrator-PostgreSql-governance-policy', 'administrator-PostgreSql-governance-commands', 'administrator-PostgreSql-governance-failures', 'administrator-SqlServer-governance-policy', 'administrator-SqlServer-governance-commands', 'administrator-SqlServer-governance-failures', 'unit', 'PostgreSql', 'SqlServer', 'PostgreSql-lifecycle-restart', 'SqlServer-lifecycle-restart',
              'PostgreSql-lifecycle-distribution', 'SqlServer-lifecycle-distribution',
              'PostgreSql-lifecycle-keyrotation-activation', 'SqlServer-lifecycle-keyrotation-activation',
              'PostgreSql-lifecycle-keyrotation-retirement', 'SqlServer-lifecycle-keyrotation-retirement'] + ['contracts-' + partition for partition in CONTRACT_PARTITIONS] + browser_labels(matrix)
    if len(labels) != len(set(labels)):
        raise ValueError('Duplicate required coverage cell')
    return [root / ('foundation-' + label) / 'coverage' / (label + '.cobertura.xml') for label in labels]


def require_inputs(root, matrix):
    reports = expected_inputs(root, matrix)
    for report in reports:
        label = report.name.removesuffix('.cobertura.xml')
        if not report.is_file() or report.stat().st_size == 0:
            raise ValueError('Missing required coverage input: ' + label)
    return len(reports)


if __name__ == '__main__':
    count = require_inputs(Path(sys.argv[1]), json.loads(sys.argv[2]))
    print(f'All {count} required coverage inputs exist.')
