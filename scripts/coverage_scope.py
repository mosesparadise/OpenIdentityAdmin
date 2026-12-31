"""Compare tracked project boundaries to the reviewed coverage policy and collector."""
from pathlib import PurePosixPath
import re
import subprocess
import xml.etree.ElementTree as ET

if __package__:
    from .coverage_bounds import require
else:
    from coverage_bounds import require

MIGRATIONS = {'IdentityPlatform.Migrations.' + suffix for suffix in ('PostgreSql', 'SqlServer')}
TOOLS = {'IdentityPlatform.' + suffix for suffix in (
    'CodeQuality', 'ProviderCompatibility.Baseline', 'BrowserInstaller', 'Governance.Driver', 'NativeClient.Driver')}
FRONTEND = {'src/frontend/IdentityPlatform.Admin.' + area + '/package.json' for area in ('Ui', 'Contracts')}
EXCLUSIONS = {'IdentityPlatform.Migrations.*', '**/obj/**', '*.Tests',
              'eng/IdentityPlatform.ProviderCompatibility.Baseline/bin/baseline/**'}


def project_scope(root, paths, solution):
    projects = {path for path in paths if path.endswith('.csproj')}
    entries = [entry.get('Path') for entry in solution.iter('Project')]
    require(sorted(projects) == sorted(entries), 'Tracked projects and solution differ')
    require({p for p in paths if p.startswith('src/') and p.endswith('/package.json')} == FRONTEND,
            'Review frontend project scope')
    product, tools = set(), set()
    for path in projects:
        name = PurePosixPath(path).stem
        if path.startswith('src/'):
            require(name.startswith('IdentityPlatform.') and not name.endswith('.Tests') and name not in product,
                    'Invalid or duplicate product module')
            product.add(name)
        elif not (path.startswith('tests/') and name.endswith('.Tests')):
            require(name not in tools and path.startswith(('eng/', 'tests/tooling/')), 'Unclassified tool')
            tools.add(name)
    require(tools == TOOLS and MIGRATIONS <= product, 'Review tool and migration scope')
    for path in projects:
        if path.startswith('src/'):
            project = ET.parse(root / path)
            require(project.find('.//AssemblyName') is None, 'Review product assembly name')
            if PurePosixPath(path).stem in MIGRATIONS:
                require(project.find('.//Compile') is None, 'Review excluded compile inputs')
                check_migrations(paths, path.rsplit('/', 1)[0] + '/')
    return product - MIGRATIONS


def check_migrations(paths, folder):
    sources = {p for p in paths if p.startswith(folder) and p.endswith('.cs')}
    snapshots = {'Platform/PlatformDbContextModelSnapshot.cs', 'Sessions/AdminSessionDbContextModelSnapshot.cs'}
    require({p.removeprefix(folder) for p in sources if p.endswith('ModelSnapshot.cs')} == snapshots,
            'Missing or unexpected migration snapshot')
    groups = set()
    for path in sources:
        name = PurePosixPath(path).name
        if re.fullmatch(r'\w+ModelSnapshot\.cs', name):
            continue
        require(re.fullmatch(r'\d{14}_\w+(\.Designer)?\.cs', name), 'Review excluded source ' + path)
        groups.add(str(PurePosixPath(path.removeprefix(folder)).parent))
        base = path.removesuffix('.cs').removesuffix('.Designer')
        require({base + '.Designer.cs', base + '.cs'} <= sources, 'Incomplete migration pair')
    require(groups == {'Platform', 'Sessions'}, 'Review migration groups')


def check_policy(policy, modules, xml):
    names = policy['requiredModules']
    require(isinstance(names, list) and all(isinstance(name, str) for name in names) and
            sorted(modules) == sorted(names), 'Product module floor mismatch')
    require(policy['minimumLineCoverage'] == .9 and policy['minimumBranchCoverage'] == .8,
            'Review per-module coverage floors')
    reasons = policy['exclusions']
    require(set(reasons) == EXCLUSIONS and all(isinstance(s, str) and s.strip() for s in reasons.values()),
            'Review coverage exclusions')
    # Pin the reviewed filter structure, ignoring whitespace and XML comments.
    expected = ET.fromstring(r"""<Configuration><CodeCoverage><ModulePaths>
      <Include><ModulePath>(^|.*[/\\])IdentityPlatform\.[^/\\]+\.dll$</ModulePath></Include>
      <Exclude><ModulePath>.*\.Tests\.dll$</ModulePath>
      <ModulePath>.*[/\\]eng[/\\]IdentityPlatform\.ProviderCompatibility\.Baseline[/\\]bin[/\\]baseline[/\\].*</ModulePath>
      <ModulePath>.*IdentityPlatform\.Migrations\..*\.dll$</ModulePath></Exclude>
      </ModulePaths><Sources><Exclude><Source>.*[/\\]obj[/\\].*</Source></Exclude></Sources>
      </CodeCoverage></Configuration>""")
    require(ET.canonicalize(ET.tostring(xml), strip_text=True) ==
            ET.canonicalize(ET.tostring(expected), strip_text=True), 'Review collector filters')
    for name in modules:
        require('IdentityPlatform.Migrations.' not in name, 'Required module excluded from collection')


def check_scope(root, policy):
    paths = subprocess.check_output(['git', 'ls-files', '-z'], cwd=root, text=True).split('\0')
    modules = project_scope(root, paths, ET.parse(root / 'IdentityPlatform.slnx'))
    check_policy(policy, modules, ET.parse(root / 'eng/coverage.xml').getroot())
