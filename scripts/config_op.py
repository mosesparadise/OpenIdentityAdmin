"""Run the private Config OP plan against both disposable managed HTTPS fixtures."""
from functools import partial
import hashlib
import http.client
import json
import os
from pathlib import Path
import re
import secrets
import signal
import ssl
import subprocess
import sys
import tempfile
import time
from urllib.parse import urlencode
from uuid import UUID

if __package__:
    from .assurance import observations, private
else:
    from assurance import observations, private

ROOT = Path(__file__).resolve().parents[1]
PROJECT = 'tests/aspire/IdentityPlatform.Administrator.Tests'
METHOD = 'Given_ManagedIssuer_When_Discovered_Then_OnlyEnabledCapabilitiesArePublished'
ASSEMBLY = 'IdentityPlatform.Administrator.Tests'
TARGET = ASSEMBLY + '.Features.ManagedApplications.ManagedInteroperabilityTests.' + METHOD
REPORT = 'discovery.trx'
INVOCATION = 'IDENTITY_CONFIG_OP_INVOCATION'
CANDIDATE = 'IDENTITY_CONFIG_OP_COMMIT'
OUTPUT = 'CONFIG_OP_OUTPUT_DIRECTORY'
CONFIGURATION = 'CONFIG_OP_CONFIGURATION_SHA256'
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


def request(method, path, query=None, body=None, *, capture=None):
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
        value = parse_response(raw)
        if capture is not None and method == 'GET':
            capture[path.partition('/')[0]] = raw
        return value
    finally:
        client.close()


def identifier(value):
    require(isinstance(value, str) and re.fullmatch('[A-Za-z0-9]{1,64}', value))
    return value


def check_success(row, source, issuer):
    if source == 'GetDynamicServerConfiguration':
        require(row.get('code_challenge_methods_supported') == ['S256'])
        require(row.get('response_types_supported') == ['code'] and row.get('response_modes_supported') == ['query'])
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


def check_info(info, test_id, plan_id, issuer):
    require(info['testId'] == test_id and info['planId'] == plan_id and info['testName'] == MODULE)
    require(info['version'] == VERSION and info['variant'] == VARIANT and info.get('publish') is None)
    require(info['config']['server'] == {'discoveryUrl': issuer + DISCOVERY})


def parse_response(raw):
    return json.loads(raw.decode('utf-8'), object_pairs_hook=unique, parse_constant=private.reject_number)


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
        check_info(info, test_id, plan_id, issuer)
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


def candidate():
    commit = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=ROOT, text=True, timeout=15).strip()
    require(not subprocess.check_output(['git', 'status', '--porcelain'], cwd=ROOT, timeout=15))
    return private.hexadecimal(commit, 40)


def record(provider, issuer):
    require(provider in PROVIDERS)
    directory = Path(os.environ[RUN_DIRECTORY])
    invocation = private.hexadecimal(os.environ[INVOCATION], 32)
    commit = candidate()
    require(os.environ[CANDIDATE] == commit)
    check_container()
    captured = {}
    evidence = run_plan(issuer, partial(request, capture=captured))
    require(candidate() == commit)
    for kind in ('info', 'log'):
        raw = captured[kind]
        evidence[kind + 'Digest'] = hashlib.sha256(raw).hexdigest()
        with (directory / f'{provider}.{kind}.json').open('xb') as stream:
            stream.write(raw)
    evidence.update(provider=provider, commit=commit, invocation=invocation,
                    configuration=private.hexadecimal(os.environ[CONFIGURATION]))
    with (directory / (provider + '.json')).open('x') as stream:
        stream.write(canonical(evidence))


def canonical(record):
    return json.dumps(record, sort_keys=True, separators=(',', ':'), allow_nan=False)


def guid(value):
    parsed = UUID(value)
    require(parsed.int and str(parsed) == value)
    return value


def marker(row, evidence):
    output = observations.one(observations.one(row, 'Output'), 'StdOut')
    lines = [line.strip() for line in (output.text or '').splitlines() if 'IdentityConfigOp' in line]
    digest = hashlib.sha256(canonical(evidence).encode()).hexdigest()
    require(len(lines) == 1)
    fields = lines[0].split()
    require(len(fields) == 7 and fields[:4] == ['IdentityConfigOp', evidence['provider'], evidence['commit'], digest])
    require(all(re.fullmatch(r'(?:0|[1-9][0-9]{0,6})(?:\.(?:0|[1-9][0-9]{0,6})){2}', v) for v in fields[4:]))
    return dict(zip(('version', 'dotnet', 'openiddict'), fields[4:]))


def executions(data, runs):
    """Check exactly two passing MTP results and bind each provider to its execution."""
    root = observations.parse(data)
    observed = observations.observe(root, {TARGET: ASSEMBLY})
    cases = {TARGET + f'(provider: "{provider}")': provider for provider in PROVIDERS}
    rows = observations.one(root, 'Results')
    require(len(rows) == len(observed) == len(cases) and {name for _, name in observed} == cases.keys())
    ids, versions = {}, {}
    for row in rows:
        provider = cases[row.attrib['testName']]
        versions[provider] = marker(row, runs[provider])
        ids[provider] = guid(row.attrib['executionId'])
    require(all(value == versions[PROVIDERS[0]] for value in versions.values()))
    return {'sha256': hashlib.sha256(data).hexdigest(), 'runId': guid(root.attrib['id']),
            'executions': ids, 'versions': versions[PROVIDERS[0]]}


def check_run(evidence, provider, commit, invocation):
    private.exact(evidence, 'planId testId issuer informational provider commit invocation configuration logDigest infoDigest')
    private.hexadecimal(evidence['configuration'])
    private.hexadecimal(evidence['logDigest'])
    private.hexadecimal(evidence['infoDigest'])
    require(evidence['provider'] == provider and provider in PROVIDERS)
    require(evidence['commit'] == private.hexadecimal(commit, 40))
    require(evidence['invocation'] == private.hexadecimal(invocation, 32))
    require(type(evidence['informational']) is int and 0 <= evidence['informational'] <= LIMIT)
    check_issuer(evidence['issuer'])
    identifier(evidence['planId'])
    identifier(evidence['testId'])


def check_runs(runs, commit, invocation):
    require(isinstance(runs, dict) and runs.keys() == set(PROVIDERS))
    for provider, evidence in runs.items():
        check_run(evidence, provider, commit, invocation)
    require(len({run['configuration'] for run in runs.values()}) == 1)
    for field in ('planId', 'testId', 'logDigest', 'infoDigest'):
        require(len({run[field] for run in runs.values()}) == len(PROVIDERS))


def receipts(directory, commit, invocation, data):
    results = {p: private.read(directory / (p + '.json')) for p in PROVIDERS}
    check_runs(results, commit, invocation)
    return dict(schema=2, commit=commit, invocation=invocation, suite=VERSION, reviewedSource=REVISION,
                image=IMAGE, plan=PLAN, module=MODULE, variant=VARIANT, runs=results, native=executions(data, results))


def run_native(directory, env):
    command = ['dotnet', 'test', '--project', PROJECT, '--no-restore', '--parallel', 'none',
               '--filter-method', TARGET, '--report-trx', '--report-trx-filename', REPORT,
               '--results-directory', str(directory), '--pre-enumerate-theories', 'on']
    with subprocess.Popen(command, cwd=ROOT, env=env, start_new_session=True,
                          stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL) as process:
        try:
            require(process.wait(timeout=900) == 0)
        finally:
            for action in (signal.SIGTERM, signal.SIGKILL):
                try:
                    os.killpg(process.pid, action)
                except ProcessLookupError:
                    break
                if action == signal.SIGTERM:
                    time.sleep(2)


def snapshots(directory, runs):
    files = {}
    for provider, run in runs.items():
        for kind in ('info', 'log'):
            name = f'{provider}.{kind}.json'
            data = private.read_bytes(directory / name)
            require(hashlib.sha256(data).hexdigest() == run[kind + 'Digest'])
            files[name] = data
    return files


def execute():
    """Emit only after both fresh receipts and both native cases agree on a clean checkout."""
    destination = Path(os.environ[OUTPUT]).absolute()
    require(destination.resolve() == destination and not destination.is_relative_to(ROOT))
    require(destination.parent.is_dir() and not destination.exists())
    configuration = private.hexadecimal(os.environ[CONFIGURATION])
    check_container()
    commit, invocation = candidate(), secrets.token_hex(16)
    with tempfile.TemporaryDirectory() as temp:
        directory = Path(temp)
        env = {**os.environ, RUN_DIRECTORY: temp, CANDIDATE: commit, INVOCATION: invocation,
               'IDENTITY_TEST_ARTIFACTS': temp, 'DOTNET_ENVIRONMENT': 'Development'}
        run_native(directory, env)
        data = private.read_bytes(directory / REPORT)
        evidence = receipts(directory, commit, invocation, data)
        require(all(row['configuration'] == configuration for row in evidence['runs'].values()))
        check_container()
        require(candidate() == commit)
        files = snapshots(directory, evidence['runs'])
        files[REPORT] = data
        destination.mkdir(mode=0o700)
        for name, content in files.items():
            with (destination / name).open('xb') as stream:
                stream.write(content)
        with (destination / 'receipt.json').open('x') as stream:
            json.dump(evidence, stream)
        print('Private Config OP receipt and native report saved.')


if __name__ == '__main__':
    os.umask(0o077)
    try:
        if len(sys.argv) == 1:
            execute()
        else:
            require(len(sys.argv) == 3 and RUN_DIRECTORY in os.environ)
            record(*sys.argv[1:])
    except Exception:
        sys.exit('Config OP incomplete. Inspect the private fixture and suite results.')
