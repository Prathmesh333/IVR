import tempfile
import unittest
from pathlib import Path
import server

class BankTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.old_db, self.old_cache = server.DB, server.CACHE
        server.DB = Path(self.temp.name) / "test.sqlite3"
        server.CACHE = Path(self.temp.name) / "cache"
        server.init_db()

    def tearDown(self):
        server.DB, server.CACHE = self.old_db, self.old_cache
        self.temp.cleanup()

    def test_account_selection_and_tools(self):
        selected = server.step("select", "2", "")
        self.assertEqual(selected["state"], "account:102")
        self.assertIn("7350", server.step(selected["state"], "1", "")["prompt"])
        self.assertIn("खर्च", server.step(selected["state"], "3", "")["prompt"])
        self.assertIn("राहुल", server.step(selected["state"], "4", "")["prompt"])

    def test_navigation_and_unknown(self):
        self.assertEqual(server.step("account:101", "#", "")["state"], "account:101")
        self.assertEqual(server.step("main", "9", "")["state"], "end")
        self.assertEqual(server.step("main", "1", "unknown")["state"], "main")

    def test_speech_cache(self):
        first = server.render("नमस्कार. आपले स्वागत आहे.")
        second = server.render("नमस्कार. आपले स्वागत आहे.")
        self.assertGreater(len(first), 320)
        self.assertEqual(first, second)
        self.assertEqual(len(list(server.CACHE.glob("*.raw"))), 1)

if __name__ == "__main__":
    unittest.main()
