import tempfile
import unittest
from pathlib import Path
import hr_menu as hr

class HrTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.old = hr.DB
        hr.DB = Path(self.temp.name) / "hr.sqlite3"
        hr.init_db()

    def tearDown(self):
        hr.DB = self.old
        self.temp.cleanup()

    def test_first_menu_tools(self):
        expected = {"1": "attendance_leave", "2": "overtime", "3": "payroll",
                    "4": "reports", "5": "employee", "6": "technical", "0": "support_callback"}
        for digit, tool in expected.items():
            with self.subTest(digit=digit):
                result = hr.step("verified:101", digit, "hr-demo-101")
                self.assertEqual(result["tool"], tool)
                self.assertTrue(result["prompt"])
                self.assertTrue(result["data"])
        self.assertEqual(hr.step("verified:101", "9", "hr-demo-101")["prompt"], hr.MAIN)

    def test_employee_data_changes_spoken_reply(self):
        a = hr.step("verified:101", "3", "hr-demo-101")
        b = hr.step("verified:102", "3", "hr-demo-102")
        self.assertEqual(a["data"]["basic_salary"], 30000)
        self.assertEqual(b["data"]["basic_salary"], 28000)
        self.assertIn("30000", a["prompt"])
        self.assertIn("28000", b["prompt"])

    def test_update_requires_confirmation(self):
        pending = hr.step("verified:101", "5", "hr-demo-101")
        self.assertEqual(hr.employee("101")["basic_salary"], 30000)
        hr.step(pending["state"], "2", "hr-demo-101")
        self.assertEqual(hr.employee("101")["basic_salary"], 30000)
        hr.step(pending["state"], "1", "hr-demo-101")
        self.assertEqual(hr.employee("101")["basic_salary"], 32000)

    def test_unknown_identity_has_no_data(self):
        result = hr.step("main", "3", "unknown")
        self.assertEqual(result["state"], "end")
        self.assertNotIn("data", result)

    def test_access_codes_and_gate(self):
        for token, code in (("hr-demo-101", "2468"), ("hr-demo-102", "1357"),
                            ("hr-demo-103", "4826"), ("hr-demo-104", "6904")):
            self.assertTrue(hr.verify_code(token, code))
            self.assertFalse(hr.verify_code(token, "0000"))
            result = hr.step("main", "3", token)
            self.assertEqual(result["state"], "pin")
            self.assertNotIn("data", result)
        self.assertFalse(hr.verify_code("hr-demo-102", "2468"))
        self.assertEqual(hr.step("verified:101", "3", "hr-demo-102")["state"], "pin")

if __name__ == "__main__":
    unittest.main()
