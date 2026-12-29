"""Run the private Config OP plan against both disposable managed HTTPS fixtures."""
import http.client
import json
import os
from pathlib import Path
import re
import ssl
import subprocess
import sys
import tempfile
import time
from urllib.parse import urlencode

ROOT = Path(__file__).resolve().parents[1]
PROJECT = 'tests/aspire/IdentityPlatform.Administrator.Tests'
METHOD = 'Given_ManagedIssuer_When_Discovered_Then_OnlyEnabledCapabilitiesArePublished'
PLAN = 'oidcc-config-certification-test-plan'
MODULE = 'oidcc-discovery-endpoint-verification'
VARIANT = {'server_metadata': 'discovery', 'client_registration': 'static_client'}
VERSION = '5.3.2'
REVISION = '11999aad62ec292f36101410d9d5b761d44903ff'
IMAGE = 'registry.gitlab.com/openid/conformance-suite@sha256:c795df1b151e0c2f2e40f17a2470991cc38bc91628449e9bb090e2372fe8b822'
PROVIDERS = ('PostgreSql', 'SqlServer')
DISCOVERY = '.well-known/openid-configuration'
LIMIT = 1 << 20
# Minimum observed successes for the reviewed static-registration discovery path.
CONDITIONS = frozenset((
    'GetDynamicServerConfiguration', 'EnsureDiscoveryEndpointResponseStatusCodeIs200',
    'CheckDiscoveryEndpointReturnedJsonContentType', 'CheckDiscEndpointDiscoveryUrl',
    'CheckDiscEndpointIssuer', 'FetchServerKeys', 'OIDCCCheckDiscEndpointGrantTypesSupported',
    'CheckDiscEndpointAllEndpointsAreHttps', 'EnsureServerConfigurationCodeChallengeMethodsSupportedIsAnArray',
))
RUN_DIRECTORY = 'IDENTITY_CONFIG_OP_DIRECTORY'


def require(condition):
    if not condition:
        raise ValueError('Config OP evidence mismatch')


def unique(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs))
    return result


def request(method, path, query=None, body=None):
    """Use only the TLS-verified local API, without proxy inheritance, redirects or mutation retries."""
    headers = {'Content-Type': 'application/json'}
    if token_file := os.environ.get('CONFIG_OP_TOKEN_FILE'):
        token = Path(token_file).read_text().strip()
        require(re.fullmatch(r'[A-Za-z0-9._~+/=-]+', token))
        headers['Authorization'] = 'Bearer ' + token
    client = http.client.HTTPSConnection('localhost', 8443, timeout=12, context=ssl.create_default_context())
    try:
        if query:
            path += '?' + urlencode(query)
        client.request(method, '/api/' + path, None if body is None else json.dumps(body), headers)
        response = client.getresponse()
        require(response.status == (201 if method == 'POST' else 200))
        require(response.headers.get_content_type() == 'application/json')
        raw = response.read(LIMIT + 1)
        require(len(raw) <= LIMIT)
        return json.loads(raw, object_pairs_hook=unique)
    finally:
        client.close()


def identifier(value):
    require(isinstance(value, str) and re.fullmatch('[A-Za-z0-9]{1,64}', value))
    return value


def check_success(row, source, issuer):
    if source == 'GetDynamicServerConfiguration':
        require(row.get('code_challenge_methods_supported') == ['S256'])
    if source in ('GetDynamicServerConfiguration', 'CheckDiscEndpointIssuer'):
        require(row.get('issuer') == issuer)
    if source == 'EnsureDiscoveryEndpointResponseStatusCodeIs200':
        require(type(row.get('http_status')) is int and row['http_status'] == 200)
    if source == 'CheckDiscEndpointDiscoveryUrl':
        require(row.get('actual') == issuer + DISCOVERY)


def check_log(logs, test_id, issuer):
    """Require the pinned module's own completion and attributable condition successes."""
    require(isinstance(logs, list))
    seen, passed = set(), set()
    previous, finished, informational = 0, None, 0
    for row in logs:
        require(isinstance(row, dict) and row.get('testId') == test_id)
        key, source, stamp = row.get('_id'), row.get('src'), row.get('time')
        require(isinstance(key, str) and re.fullmatch(test_id + r'-[A-Za-z0-9]{32}', key) and key not in seen)
        seen.add(key)
        require(isinstance(source, str) and source.strip())
        require(type(stamp) is int and stamp > 0 and stamp >= previous)
        require(source not in ('OIDCCCheckDiscEndpointGrantTypesSupportedDynamic',
                               'OIDCCCheckDiscEndpointResponseTypesSupportedDynamic'))
        require(finished is None or stamp == finished)  # Ties have no guaranteed order.
        previous = stamp
        if row.get('result') == 'FINISHED':
            require(finished is None and source == MODULE and row.get('testmodule_result') == 'PASSED')
            finished = stamp
            continue
        require('testmodule_result' not in row)
        if 'result' not in row:
            continue
        require(row['result'] in ('SUCCESS', 'INFO'))
        if row['result'] == 'INFO':
            require(source not in CONDITIONS)
            informational += 1
            continue
        check_success(row, source, issuer)
        passed.add(source)
    require(finished is not None and CONDITIONS <= passed)
    return informational


def check_issuer(issuer):
    require(isinstance(issuer, str) and re.fullmatch(r'https://localhost:[1-9][0-9]{0,4}/', issuer))
    port = int(issuer.split(':')[-1][:-1])
    require(1024 <= port <= 65535 and port != 8443)


def run_plan(issuer, api=request):
    """Require the complete pinned plan and its own terminal result for the actual issuer."""
    check_issuer(issuer)
    config = {'server': {'discoveryUrl': issuer + DISCOVERY}}
    plan = api('POST', 'plan', {'planName': PLAN, 'variant': '{}'}, config)
    require(plan['name'] == PLAN and plan.get('publish') is None)
    require(isinstance(plan['modules'], list) and len(plan['modules']) == 1)
    module = plan['modules'][0]
    require(module['testModule'] == MODULE and module['variant'] == VARIANT and module.get('instances') in (None, []))
    plan_id = identifier(plan['id'])
    test = api('POST', 'runner', {'test': MODULE, 'plan': plan_id, 'variant': json.dumps(VARIANT)})
    require(test['name'] == MODULE and test.get('publish') is None)
    test_id = identifier(test['id'])
    deadline = time.monotonic() + 90
    while time.monotonic() < deadline:
        info = api('GET', 'info/' + test_id)
        require(info['testId'] == test_id and info['planId'] == plan_id and info['testName'] == MODULE)
        require(info['version'] == VERSION and info['variant'] == VARIANT and info.get('publish') is None)
        require(info['config']['server'] == config['server'])
        if info['status'] == 'FINISHED':
            require(info['result'] == 'PASSED')
            logs = api('GET', 'log/' + test_id)
            informational = check_log(logs, test_id, issuer)
            if time.monotonic() >= deadline:
                raise TimeoutError()
            return {'planId': plan_id, 'testId': test_id, 'issuer': issuer, 'informational': informational}
        require(info['status'] in ('CREATED', 'CONFIGURING', 'CONFIGURED', 'RUNNING', 'WAITING'))
        require(info.get('result') in (None, 'UNKNOWN', 'PASSED'))
        time.sleep(1)
    raise TimeoutError()


def check_container():
    """Require a running suite created from the reviewed immutable image reference."""
    state = subprocess.check_output(
        ['docker', 'container', 'inspect', '--format', '{{.Config.Image}} {{.State.Running}}', 'identity-config-op'],
        text=True, timeout=10)
    require(state.strip() == IMAGE + ' true')


def record(provider, issuer):
    require(provider in PROVIDERS)
    check_container()
    evidence = run_plan(issuer)
    with (Path(os.environ[RUN_DIRECTORY]) / (provider + '.json')).open('x') as stream:
        json.dump(evidence, stream)


def receipts(directory):
    """Refuse missing providers and reused execution identifiers."""
    results = {}
    for provider in PROVIDERS:
        evidence = json.loads((Path(directory) / (provider + '.json')).read_text(), object_pairs_hook=unique)
        require(set(evidence) == {'planId', 'testId', 'issuer', 'informational'})
        require(type(evidence['informational']) is int and evidence['informational'] >= 0)
        check_issuer(evidence['issuer'])
        for field in ('planId', 'testId'):
            identifier(evidence[field])
            require(all(previous[field] != evidence[field] for previous in results.values()))
        results[provider] = evidence
    return results


def execute():
    """Run both provider cases in one invocation. Never accept stale receipts or an empty test selection."""
    check_container()
    commit = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True).strip()
    require(not subprocess.check_output(['git', 'status', '--porcelain'], cwd=ROOT))
    with tempfile.TemporaryDirectory() as directory:
        env = {**os.environ, RUN_DIRECTORY: directory}
        subprocess.run(['dotnet', 'test', '--project', PROJECT, '--no-restore', '--parallel', 'none',
                        '--filter-method', '*ManagedInteroperabilityTests.' + METHOD], cwd=ROOT, env=env,
                       check=True, timeout=900, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        results = receipts(directory)
        check_container()
        print(json.dumps(dict(commit=commit, suite=VERSION, reviewedSource=REVISION, image=IMAGE,
                              plan=PLAN, module=MODULE, variant=VARIANT, runs=results)))


if __name__ == '__main__':
    try:
        if len(sys.argv) == 1:
            execute()
        else:
            require(len(sys.argv) == 3 and RUN_DIRECTORY in os.environ)
            record(*sys.argv[1:])
    except Exception:
        sys.exit('Config OP incomplete. Inspect the private fixture and suite results.')
