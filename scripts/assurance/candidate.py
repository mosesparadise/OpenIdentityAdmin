"""Offline checks for a private pair of Config OP fixture runs. No release verdict."""
import hashlib
from pathlib import Path
import sys

from . import private
from .reviews import require

if __package__ == 'assurance':
    import config_op as op
else:
    from .. import config_op as op

VERSIONS = ('version', 'dotnet', 'openiddict')
PROFILE = {'pkce': ['S256'], 'responseType': 'code', 'responseMode': 'query',
           'registration': 'static_client'}
PIN = dict(suite=op.VERSION, reviewedSource=op.REVISION, image=op.IMAGE,
           plan=op.PLAN, module=op.MODULE, variant=op.VARIANT)


def pinned_file(path, expected):
    data = private.read_bytes(path)
    require(hashlib.sha256(data).hexdigest() == private.hexadecimal(expected), 'file mismatch')
    return private.decode(data)


def profile(folder, revision, configuration):
    common = pinned_file(folder / 'profile.json', configuration)
    private.exact(common, 'schema revision version dotnet openiddict pkce administratorPar responseType '
                  'responseMode registration clients deployments')
    require(type(common['schema']) is int and common['schema'] == 1, 'profile schema')
    require(common['revision'] == private.hexadecimal(revision, 40), 'profile revision')
    require(common['administratorPar'] is True and all(common[k] == v for k, v in PROFILE.items()), 'profile')
    private.hexadecimal(common['clients'])
    private.exact(common['deployments'], ' '.join(op.PROVIDERS))
    for provider, digest in common['deployments'].items():
        deployment = pinned_file(folder / (provider + '.deployment.json'), digest)
        private.exact(deployment, 'provider revision version dotnet openiddict clients manifest tls')
        require(deployment['provider'] == provider, 'deployment provider')
        require(all(deployment[k] == common[k] for k in ('revision', 'clients', *VERSIONS)), 'deployment identity')
        for field in ('manifest', 'tls'):
            private.hexadecimal(deployment[field])
    return {key: common[key] for key in VERSIONS}


def receipt(folder, revision, configuration):
    evidence = private.read(folder / 'receipt.json')
    private.exact(evidence, 'schema commit invocation suite reviewedSource image plan module variant runs native')
    require(type(evidence['schema']) is int and evidence['schema'] == 2, 'receipt schema')
    require(all(evidence[k] == v for k, v in PIN.items()) and evidence['commit'] == revision, 'suite or commit')
    runs = evidence['runs']
    op.check_runs(runs, revision, evidence['invocation'])
    require(all(r['configuration'] == configuration for r in runs.values()), 'profile mismatch')
    observed = op.executions(private.read_bytes(folder / op.REPORT), runs)
    require(evidence['native'] == observed, 'native report')
    return runs, observed['versions']


def plan(files, provider, run):
    info = op.parse_response(files[provider + '.info.json'])
    op.check_info(info, run['testId'], run['planId'], run['issuer'])
    require(info['status'] == 'FINISHED' and info['result'] == 'PASSED', 'terminal result')
    logs = op.parse_response(files[provider + '.log.json'])
    count = op.check_log(logs, run['testId'], run['issuer'])
    require(count == run['informational'], 'informational entries')
    return count


def paired_runs(folder, revision, configuration):
    versions = profile(folder, revision, configuration)
    runs, actual = receipt(folder, revision, configuration)
    require(versions == actual, 'running versions')
    files = op.snapshots(folder, runs)
    return runs, {provider: plan(files, provider, run) for provider, run in runs.items()}


def reconcile(folder, revision, configuration):
    return paired_runs(folder, revision, configuration)[1]


def evaluate(folder, revision, configuration):
    counts = reconcile(folder, revision, configuration)
    return {'scope': 'config-op-fixtures', 'providers': len(counts), 'informational': counts,
            'blockers': {'review_informational': sum(counts.values())} if any(counts.values()) else {},
            'manual_review_required': True, 'release_approval': False}


if __name__ == '__main__':
    sys.exit(private.run(sys.argv[1:], evaluate, Path))
