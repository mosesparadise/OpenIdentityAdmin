"""Exercise route drift independently of the current checked-in register."""
import unittest
from check_interface_inventory import require_routes, workspace


class InventoryTests(unittest.TestCase):
    def test_reviewed_document_route_is_required_exactly_once(self):
        source = 'const string Home = "/"; [Home] = document, [Prefix + Script] = Read()'
        table = '| React | `/` | Shell |'
        self.assertEqual(['/'], workspace(source))
        require_routes(table, 'React', workspace(source))
        for actual in ([], ['/', '/'], ['/new'], ['/', '/new']):
            with self.assertRaises(ValueError):
                require_routes(table, 'React', actual)


if __name__ == '__main__':
    unittest.main()
