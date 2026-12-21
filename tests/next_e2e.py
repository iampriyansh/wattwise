import os
import unittest
from pathlib import Path

from playwright.sync_api import sync_playwright


class NextDashboardE2E(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.playwright = sync_playwright().start()
        cls.browser = cls.playwright.chromium.launch(headless=True)

    @classmethod
    def tearDownClass(cls):
        cls.browser.close()
        cls.playwright.stop()

    def test_login_building_simulation_and_screenshot(self):
        page = self.browser.new_page(viewport={"width": 1440, "height": 1000})
        page.goto("http://127.0.0.1:3000/login", wait_until="networkidle")
        page.get_by_label("Email").fill(os.environ["BOOTSTRAP_ADMIN_EMAIL"])
        page.get_by_label("Password").fill(os.environ["BOOTSTRAP_ADMIN_PASSWORD"])
        page.get_by_role("button", name="Sign in").click()
        page.wait_for_url("**/dashboard")
        page.get_by_label("Building name").fill("CI Lecture Hall")
        page.get_by_label("Campus").fill("CI Campus")
        page.get_by_label("Building code").fill("CI-01")
        page.get_by_label("Floor area (m2)").fill("2400")
        page.get_by_label("Occupancy capacity").fill("250")
        page.get_by_role("button", name="Save building").click()
        page.get_by_role("option", name="CI Lecture Hall - CI Campus").wait_for()
        page.get_by_label("Building").select_option(label="CI Lecture Hall - CI Campus")
        page.get_by_label("Outdoor peak temperature (C)").fill("38")
        page.get_by_label("Occupants").fill("100")
        page.get_by_role("button", name="Optimize scenario").click()
        page.get_by_text("Model: Python thermal digital twin.", exact=False).wait_for(timeout=120_000)
        screenshot = Path("docs/current-screenshots/dashboard-test.png")
        screenshot.parent.mkdir(parents=True, exist_ok=True)
        page.screenshot(path=str(screenshot), full_page=True)
        self.assertIn("Energy reduction", page.locator("body").inner_text())
        page.close()


if __name__ == "__main__":
    unittest.main()
