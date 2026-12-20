"""Exercise route drift independently of the current checked-in register."""
from pathlib import Path
from xml.etree import ElementTree
from tempfile import TemporaryDirectory
import unittest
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
