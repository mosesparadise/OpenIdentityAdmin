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
        if re.search(r'^@page\b', source, re.MULTILINE):
            route = re.findall(r'^@page +"([^"]+)"\s*$', source, re.MULTILINE)
            if len(route) != 1:
                raise ValueError(f'Unrecognized issuer entry point in {path.name}')
            yield route[0], path.relative_to(root).as_posix()


def require_pages(table, root):
    pages = list(issuer_pages(root))
    require_routes(table, 'Razor', [route for route, _ in pages])
    for route, source in pages:
        if f'| Razor | `{route}` | `{source}` |' not in table:
            raise ValueError(f'Issuer page mapping changed for {route}')


SIGN_IN = (
    'Shared/_Layout', 'Shared/_AdministratorCode', 'Shared/_AdministratorPassword',
    'Mfa/Login', 'Mfa/Index', 'Browser/Login', 'Browser/Mfa', 'Enrollment/Index',
    'Login/Index', 'Login/Complete',
)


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


def require_english(resources, keys):
    entries = set()
    for entry in resources.findall('data'):
        name = entry.get('name', '').strip()
        if not name or name in entries or not entry.findtext('value', '').strip():
            raise ValueError('Empty or duplicate AccountText resource')
        entries.add(name)
    if keys != entries:
        raise ValueError(f'AccountText references changed. Missing {sorted(keys - entries)}, unused {sorted(entries - keys)}')
    print(f'Neutral AccountText resources verified: {len(entries)}')


def require_sign_in(root):
    views = {name: (root / f'{name}.cshtml').read_text(encoding='utf-8-sig') for name in SIGN_IN}
    model = (root / 'Login/Index.cshtml.cs').read_text(encoding='utf-8-sig')
    resources = ElementTree.parse(root / 'Shared/AccountText.resx').getroot()
    require_english(resources, account_keys(views, model))


def main():
    table = REGISTER.read_text(encoding='utf-8')
    require_pages(table, ACCOUNTS)
    require_sign_in(ACCOUNTS)
    require_routes(table, 'React', workspace(ASSETS.read_text(encoding='utf-8')))


if __name__ == '__main__':
    main()
