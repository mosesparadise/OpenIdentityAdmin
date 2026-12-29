"""Inventory restricted evidence offline. Never publish, sign, submit or grant approval."""
from datetime import datetime, timezone
import json
from pathlib import Path
import sys

from . import candidate, findings, private
from .reviews import register, require

MAX_EXPORT = 256 * 1024 * 1024
EXTERNAL = ('submission_status', 'listing', 'mark_authorization')
SUPPORT = ('conditions', 'asvs', 'threat_model', 'regressions', 'deployment', 'independent_assessment',
           'provider_scope', 'representative', 'declaration', 'fee_or_waiver', 'client_deactivation',
           'credential_revocation') + EXTERNAL


def template():
    return {'schema': 1, 'revision': None, 'configuration': None, 'basic': None, 'config': None,
            'findings': None, 'support': dict.fromkeys(SUPPORT)}


def supporting(records):
    private.exact(records, ' '.join(SUPPORT))
    missing = []
    today = datetime.now(timezone.utc).date()
    for key, record in records.items():
        if record is None:
            missing.append(key)
            continue
        private.exact(record, 'owner recorded sha256')
        private.identity(record['owner'])
        require(register.calendar(record['recorded'], 'recorded') <= today, 'future evidence')
        private.hexadecimal(record['sha256'])
    return sorted(missing)


def config_inventory(folder, exports, revision, configuration):
    if exports is None:
        return {'state': 'absent', 'exports': 0, 'informational': None}
    private.exact(exports, ' '.join(candidate.op.PROVIDERS))
    runs, counts = candidate.paired_runs(folder, revision, configuration)
    seen = set()
    for provider, item in exports.items():
        if item is None:
            continue
        private.exact(item, 'planId testId sha256')
        require(all(item[key] == runs[provider][key] for key in ('planId', 'testId')), 'export reference')
        digest = private.digest(folder / (provider + '.export'), MAX_EXPORT)
        require(private.hexadecimal(item['sha256']) == digest and digest not in seen, 'export bytes')
        seen.add(digest)
    state = 'incomplete' if len(seen) != len(runs) else 'awaiting_review'
    return {'state': state, 'exports': len(seen), 'informational': counts}


def evaluate(folder, revision, configuration):
    record = private.read(folder / 'submission.json')
    private.exact(record, ' '.join(template()))
    require(type(record['schema']) is int and record['schema'] == 1, 'inventory version')
    private.candidate(record, revision, configuration)
    require(record['basic'] is None, 'A-001')
    config = config_inventory(folder, record['config'], revision, configuration)
    missing = supporting(record['support'])
    blockers = {'basic_op': 'A-001', 'config_op': config['state'], 'independent_review_required': True}
    pending = sorted(set(missing) - set(EXTERNAL))
    if pending:
        blockers['missing_references'] = pending
    if config['informational'] and any(config['informational'].values()):
        blockers['review_informational'] = sum(config['informational'].values())
    residual = None
    if record['findings'] is None:
        blockers['missing_findings'] = True
    else:
        register_data = candidate.pinned_file(folder / 'findings.json', record['findings'])
        assessment = record['support']['independent_assessment']
        if assessment is not None:
            require(assessment['sha256'] == register_data['report'], 'assessment mismatch')
        result = findings.evaluate(register_data, revision, configuration)
        residual = result['residual']
        if result['blockers']:
            blockers['findings'] = result['blockers']
    return {'scope': 'private-inventory', 'basic': 'blocked', 'config': config, 'residual': residual,
            'external_records_missing': sorted(set(missing) & set(EXTERNAL)),
            'blockers': blockers, 'submission_authorized': False, 'release_approval': False,
            'export_contents_verified': False, 'provider_attribution_verified': False, 'certified': False}


if __name__ == '__main__':
    if sys.argv[1:] == ['--template']:
        print(json.dumps(template(), indent=2))
    else:
        sys.exit(private.run(sys.argv[1:], evaluate, Path))
