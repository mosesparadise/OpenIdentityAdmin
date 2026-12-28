"""List ASVS decision and reference gaps without disclosing assessment or assignment text."""
from collections import Counter
import json
import sys

if __package__ == 'assurance':
    import check_assurance as register
else:
    from .. import check_assurance as register


PUBLIC_ROLES = frozenset({'ENG', 'AUTH', 'API', 'UX', 'OPS', 'DATA', 'SEC'})


def entry(row, source, roles):
    """Project only validated catalogue identifiers, state labels, role codes and field presence."""
    references = {
        'implementation': register.text(row['implementation']),
        'method': any(register.text(row[k]) for k in ('automated_tests', 'manual_assessment')),
        'record': register.text(row['evidence']),
        'date': register.text(row['evidence_date']),
        'scope': register.text(row['evidence_scope']),
    }
    missing = [key for key, present in references.items() if not present]
    state = 'all_fields' if not missing else 'partial' if any(references.values()) else 'empty'
    return {
        'control': row['control_id'], 'chapter': source['chapter_id'], 'section': source['section_id'],
        'level': int(source['L']), 'triage': row['triage'], 'role': row['owner'],
        'assigned': roles[row['owner']]['named_owner'] is not None,
        'applicability': row['applicability'], 'result': row['result'],
        'references': state, 'missing': missing,
    }


def report(root=register.ROOT):
    rows, official, roles = register.snapshot(root)
    register.require(roles.keys() == PUBLIC_ROLES, 'unexpected role inventory')
    by_id = {row['source_id']: row for row in rows}
    items = [entry(by_id[key], source, roles) for key, source in official.items()]
    totals = {field: dict(Counter(str(item[field]) for item in items))
              for field in ('role', 'level', 'triage', 'applicability', 'result', 'references')}
    return {
        'format': 1, 'scope': 'register-inventory', 'version': register.PIN['version'],
        'catalogue_sha256': register.PIN['sha256'], 'count': len(items), 'totals': totals,
        'unassigned_roles': sorted(key for key, role in roles.items() if role['named_owner'] is None),
        'unassigned_controls': sum(not item['assigned'] for item in items),
        'controls': items,
    }


def main(root=register.ROOT):
    try:
        output = json.dumps(report(root), sort_keys=True, indent=2)
    except (ValueError, TypeError, OSError, RuntimeError, LookupError):
        print('Cannot verify the ASVS register.', file=sys.stderr)
        return 1
    print(output)
    return 0


if __name__ == '__main__':
    sys.exit(main())
