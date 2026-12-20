"""Compare the reviewed presentation inventory with the actual workspace and issuer entry points."""
from pathlib import Path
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


def main():
    table = REGISTER.read_text(encoding='utf-8')
    require_pages(table, ACCOUNTS)
    require_routes(table, 'React', workspace(ASSETS.read_text(encoding='utf-8')))


if __name__ == '__main__':
    main()
