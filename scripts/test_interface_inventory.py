"""Exercise route drift independently of the current checked-in register."""
from pathlib import Path
from xml.etree import ElementTree
from tempfile import TemporaryDirectory
import unittest
from shutil import copytree, ignore_patterns
from check_interface_inventory import ACCOUNTS, REGISTER, require_views
from check_interface_inventory import account_keys, require_english, require_pages, require_routes, workspace


class InventoryTests(unittest.TestCase):
    def test_reviewed_document_route_is_required_exactly_once(self):
        source = 'const string Home = "/"; [Home] = document, [Prefix + Script] = Read()'
        table = '| React | `/` | Shell |'
        self.assertEqual(['/'], workspace(source))
        require_routes(table, 'React', workspace(source))
        for actual in ([], ['/', '/'], ['/new'], ['/', '/new']):
            with self.assertRaises(ValueError):
                require_routes(table, 'React', actual)

    def test_only_explicit_pages_are_registered_and_bound_to_their_sources(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            page = root / 'Page.cshtml'
            (root / '_Layout.cshtml').write_text('<main></main>')
            page.write_text('@page "/pilot"\n<h1>Title</h1>')
            table = '| Razor | `/pilot` | `Page.cshtml` |'
            require_pages(table, root)
            with self.assertRaises(ValueError):
                require_pages(table.replace('Page', 'Other'), root)
            page.write_text('@page')
            with self.assertRaises(ValueError):
                require_pages(table, root)

    def test_indented_routes_count_and_duplicate_directives_fail(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            page = root / 'Page.cshtml'
            table = '| Razor | `/pilot` | `Page.cshtml` |'
            page.write_text('  @page "/pilot"')
            require_pages(table, root)
            page.write_text('@page "/pilot"\n  @page')
            with self.assertRaises(ValueError):
                require_pages(table, root)

    def test_all_views_require_their_own_resources_and_shared_controls(self):
        table = REGISTER.read_text(encoding='utf-8')
        cases = [
            ('Shared/_RecoveryCodes.cshtml', None, None),
            ('Devices/Index.cshtml', '</h1>', ' Inline</h1>'),
            ('Devices/Index.cshtml', '<input ', '<input aria-label="Inline" '),
            ('Security/Index.cshtml', 'Copy["IndividualGrant"]', 'Copy["Absent"]'),
            ('Authenticator/_Setup.cshtml', '"Connect"', '"MissingKey"'),
            ('Registration/Start.cshtml', 'Accounts.Registration', 'Accounts.Federation'),
            ('Federation/Callback.cshtml', '"SignIn"', '"Unreviewed"'),
            ('Passkeys/_ManageForm.cshtml', 'Text["Help"]', 'Text[Model.Key]'),
            ('SelfService/ForgotModel.resx', '</root>', '<data name="Unused"><value>Extra</value></data></root>'),
        ]
        with TemporaryDirectory() as folder:
            root = copytree(ACCOUNTS, Path(folder) / 'views', ignore=ignore_patterns('*.cs'))
            (root / 'Login/Index.cshtml.cs').write_bytes((ACCOUNTS / 'Login/Index.cshtml.cs').read_bytes())
            require_views(root, table)
            for file, before, after in cases:
                with self.subTest(file=file, before=before):
                    path = root / file
                    original = path.read_text(encoding='utf-8')
                    if before is None:
                        path.unlink()
                    else:
                        self.assertIn(before, original)
                        path.write_text(original.replace(before, after), encoding='utf-8')
                    with self.assertRaises(ValueError):
                        require_views(root, table)
                    path.write_text(original, encoding='utf-8')

    def test_neutral_account_text_must_match_static_references(self):
        view = '@{ ViewData["Title"] = Copy["Label"]; }<p>@Copy["Label"]</p>'
        model = 'const string Message = "Denied"; Error = text[Message].Value;'
        keys = account_keys({'Entry': view}, model)
        self.assertEqual({'Label', 'Denied'}, keys)
        for source, code in ((view, 'Error = "Inline";'), ('@Copy[name]', model), ('<p>Label</p>', model)):
            with self.assertRaises(ValueError):
                account_keys({'Entry': source}, code)
        label = '<data name="Label"><value>Title</value></data>'
        denied = '<data name="Denied"><value>Try again</value></data>'
        require_english(ElementTree.fromstring(f'<root>{label}{denied}</root>'), keys)
        for case in ('', denied * 2, denied.replace('Try again', '  '),
                     denied.replace('Denied', 'Wrong'), denied + label.replace('Label', 'Extra')):
            with self.assertRaises(ValueError):
                require_english(ElementTree.fromstring(f'<root>{label}{case}</root>'), keys)


if __name__ == '__main__':
    unittest.main()
