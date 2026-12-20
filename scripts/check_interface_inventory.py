"""Compare the reviewed presentation inventory with the actual workspace and issuer entry points."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BACKEND = ROOT / 'src/backend'
ASSETS = BACKEND / 'IdentityPlatform.Admin.Bff/Features/AdminUi/AdministratorUiAssets.cs'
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


def main():
    table = REGISTER.read_text(encoding='utf-8')
    require_routes(table, 'React', workspace(ASSETS.read_text(encoding='utf-8')))


if __name__ == '__main__':
    main()
