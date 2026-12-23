"""Compare the reviewed presentation inventory with the actual workspace and issuer entry points."""
from pathlib import Path
from xml.etree import ElementTree
import re

ROOT = Path(__file__).resolve().parents[1]
BACKEND = ROOT / 'src/backend'
ASSETS = BACKEND / 'IdentityPlatform.Admin.Bff/Features/AdminUi/AdministratorUiAssets.cs'
ACCOUNTS = BACKEND / 'IdentityPlatform.AuthServer/Features/Accounts'
REGISTER = ROOT / 'docs/engineering/interface-inventory.md'


def workspace(source):
    constants = dict(re.findall(r'const string (\w+) = "([^"]+)";', source))
    names = re.findall(r'\[([^\]]+)\]\s*=\s*document\b', source)
    return [constants[name] for name in names]


def require_routes(table, kind, actual):
    recorded = re.findall(rf'^\| {kind} \| `([^`]+)` \|', table, re.MULTILINE)
    if not actual or len(set(actual)) != len(actual) or sorted(actual) != sorted(recorded):
        raise ValueError(f'{kind} route inventory changed. Review docs/engineering/interface-inventory.md')
    print(f'{kind} routes verified: {len(actual)}')


def issuer_pages(root):
    for path in sorted(root.rglob('*.cshtml')):
        source = path.read_text(encoding='utf-8-sig')
        directives = re.findall(r'^[ \t]*@page\b', source, re.MULTILINE)
        if directives:
            route = re.findall(r'^[ \t]*@page +"([^"]+)"\s*$', source, re.MULTILINE)
            if len(directives) != 1 or len(route) != 1:
                raise ValueError(f'Unrecognized issuer entry point in {path.name}')
            yield route[0], path.relative_to(root).as_posix()


def require_pages(table, root):
    pages = list(issuer_pages(root))
    require_routes(table, 'Razor', [route for route, _ in pages])
    for route, source in pages:
        if f'| Razor | `{route}` | `{source}` |' not in table:
            raise ValueError(f'Issuer page mapping changed for {route}')


SHARED = {'Shared/_Layout', 'Shared/_AdministratorCode', 'Shared/_AdministratorPassword',
          'Shared/_RecoveryCodes', 'Authenticator/_Setup', 'Federation/_Review', 'Passkeys/_ManageForm'}
FEATURES = {'Authenticator': 'VerifyModel', 'OrdinarySession': 'AccountModel',
            'Registration': 'StartModel', 'SelfService': 'ForgotModel',
            'Passkeys': 'PasskeyLoginModel', 'Federation': 'StartModel'}
NAMESPACE = 'IdentityPlatform.AuthServer.Features.Accounts.'
PASSKEY_LINKS = {'Browser/Login', 'Mfa/Login', 'Recovery/Index', 'Security/Replacement', 'Security/Index'}


def families(name):
    feature = name.split('/')[0]
    if feature == 'AdministratorPasskeys':
        feature = 'Passkeys'
    result = {'Text': feature + '/' + FEATURES[feature]} if feature in FEATURES else {'Copy': 'AccountText'}
    if name in PASSKEY_LINKS:
        result['PasskeyText'] = 'Passkeys/PasskeyLoginModel'
    return result


def bindings(name, source):
    """Bind each alias to its exact namespace, including the two unrelated StartModel classes."""
    expected = families(name)
    aliases = re.findall(r'^@inject Microsoft.Extensions.Localization.IStringLocalizer<([\w.]+)> (\w+)$', source, re.M)
    if sorted(alias for _, alias in aliases) != sorted(expected):
        raise ValueError(f'Check localizer declarations in {name}')
    for model, alias in aliases:
        family = expected[alias]
        qualified = NAMESPACE + family.replace('/', '.')
        if model != qualified and not (qualified.endswith('.' + model) and
                '@using ' + qualified.rsplit('.', 1)[0] in source.splitlines()):
            raise ValueError(f'Unexpected localizer in {name}')
    return expected


def account_keys(views, model):
    """Require literal resource lookups in Razor and named constants in the pilot model."""
    keys = set()
    for name, source in views.items():
        references = re.findall(r'\bCopy\s*\[\s*"(\w+)"\s*\]', source)
        if not references or len(references) != len(re.findall(r'\bCopy\s*\[', source)):
            raise ValueError(f'Unrecognized AccountText binding in {name}')
        keys.update(references)
    constants = dict(re.findall(r'\b(\w+)\s*=\s*"(\w+)"', model))
    errors = re.findall(r'\bError\s*=\s*text\[(\w+)\]\.Value;', model)
    if not errors or len(errors) != len(re.findall(r'\bError\s*=(?!=)', model)):
        raise ValueError('Pilot error must resolve an AccountText resource')
    return keys.union(constants[key] for key in errors)


def require_english(resources, keys, family='AccountText'):
    entries = set()
    for entry in resources.findall('data'):
        name = entry.get('name', '').strip()
        if not name or name in entries or not entry.findtext('value', '').strip():
            raise ValueError(f'Empty or duplicate {family} resource')
        entries.add(name)
    if keys != entries:
        raise ValueError(f'{family} references changed. Missing {sorted(keys - entries)}, unused {sorted(entries - keys)}')
    print(f'Neutral {family} resources verified: {len(entries)}')


def feature_keys(name, source, alias):
    """Inspect literal keys on each side of conditional expressions and provider format calls."""
    expressions = re.findall(rf'\b{alias}\[([^\]]+)\]', source)
    keys = set()
    for expression in expressions:
        if name == 'Federation/_Review' and expression == 'Model.Action':
            keys.update(('Remove', 'SignIn', 'Link'))
            continue
        choice = expression.removesuffix(', Model.Provider')
        literals = re.findall(r'"(\w+)"', choice)
        if not literals or len(literals) != choice.count('?') + 1 or choice.count('"') != len(literals) * 2:
            raise ValueError(f'Unexpected resource expression in {name}')
        keys.update(literals)
    if not keys:
        raise ValueError(f'Missing resource references in {name}')
    return keys


def check_markup(name, source):
    """Catch common hard-coded visible text, page titles and accessible names alongside localized copy."""
    for line in source.splitlines():
        if re.search(r'\b(?:aria-label|title|placeholder|alt)="[A-Za-z]|ViewData\["Title"\]\s*=\s*"', line):
            raise ValueError(f'Inline title or label in {name}')
        # The literal protocol scope stays in a code element. Razor comparisons are not markup.
        line = line.replace('<code>openid</code>', '').replace('>=', '').replace('=>', '')
        if line.startswith('@inject'):
            continue
        if re.search(r'>\s*[A-Za-z]|^\s*[A-Za-z][^<>]*</|\]\s+[A-Za-z][^<>]*</', line):
            raise ValueError(f'Inline page text in {name}')


def require_review_actions(views):
    """Only the three reviewed action keys can reach the shared federation control."""
    uses = [line.strip() for source in views.values() for line in source.splitlines()
            if '<partial name="_Review"' in line]
    expected = [
        """<partial name="_Review" model='(ticket, true, "Remove")' />""",
        """<partial name="_Review" model='(ticket, Model.Linking, Model.Linking ? "Link" : "SignIn")' />""",
    ]
    if sorted(uses) != sorted(expected):
        raise ValueError('Review federation action keys')


def require_views(root, table):
    pages = {path[:-7] for _, path in issuer_pages(root)}
    views = {path.relative_to(root).as_posix()[:-7]: path.read_text(encoding='utf-8-sig')
             for path in root.rglob('*.cshtml') if path.name not in ('_ViewImports.cshtml', '_ViewStart.cshtml')}
    if set(views) != pages | SHARED:
        raise ValueError('Review added or removed issuer partials')
    require_review_actions(views)
    copies, resources = {}, {}
    for name, source in views.items():
        aliases = bindings(name, source)
        check_markup(name, source)
        if name in pages:
            coverage = ' + '.join(aliases.values())
            if f'| `{name}.cshtml` | {coverage} |' not in table:
                raise ValueError(f'Check recorded text coverage for {name}')
        for alias, family in aliases.items():
            if alias == 'Copy':
                copies[name] = source
            else:
                resources.setdefault(family, set()).update(feature_keys(name, source, alias))
    model = (root / 'Login/Index.cshtml.cs').read_text(encoding='utf-8-sig')
    resources['AccountText'] = account_keys(copies, model)
    for family, keys in sorted(resources.items()):
        require_english(ElementTree.parse(root / f'{family}.resx').getroot(), keys, family)
    print(f'Issuer views verified: {len(pages)} pages and {len(SHARED)} shared views')


def main():
    table = REGISTER.read_text(encoding='utf-8')
    require_pages(table, ACCOUNTS)
    require_views(ACCOUNTS, table)
    require_routes(table, 'React', workspace(ASSETS.read_text(encoding='utf-8')))


if __name__ == '__main__':
    main()
