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

    def test_campus_operations_from_login_to_exports(self):
        page = self.browser.new_page(viewport={"width": 1440, "height": 1000})
        origin = "http://127.0.0.1:3000"
        page.goto(f"{origin}/login", wait_until="networkidle")
        page.get_by_label("Email").fill(os.environ["BOOTSTRAP_ADMIN_EMAIL"])
        page.get_by_label("Password").fill(os.environ["BOOTSTRAP_ADMIN_PASSWORD"])
        page.get_by_role("button", name="Sign in").click()
        page.wait_for_url("**/dashboard")
        page.get_by_role("button", name="Load demo campus").click()
        page.get_by_text("Synthetic campus loaded.").wait_for(timeout=120_000)
        page.get_by_role("heading", name="Hourly demand forecast").wait_for()
        page.get_by_role("heading", name="Occupancy heatmap").wait_for()
        screenshot = Path("docs/current-screenshots/dashboard-test.png")
        screenshot.parent.mkdir(parents=True, exist_ok=True)
        page.screenshot(path=str(screenshot), full_page=True)

        page.get_by_role("link", name="Buildings", exact=True).click()
        page.get_by_role("button", name="Add building").click()
        page.get_by_label("Building name").fill("CI Lecture Hall")
        page.get_by_label("Building code").fill("CI-01")
        page.get_by_label("Floor area (m2)").fill("2400")
        page.get_by_label("Occupancy capacity").fill("250")
        page.get_by_role("button", name="Save building").click()
        page.get_by_text("Saved building.", exact=True).wait_for()
        page.get_by_role("link", name="Scenario Simulator").click()
        building = page.get_by_label("Building", exact=True)
        option = building.locator("option", has_text="CI Lecture Hall")
        option.wait_for(state="attached")
        building.select_option(value=option.get_attribute("value"))
        page.get_by_label("Outdoor peak temperature (C)").fill("38")
        page.get_by_label("Occupants").fill("100")
        page.get_by_role("button", name="Optimize scenario").click()
        page.get_by_text("Model: Python thermal digital twin.", exact=False).wait_for(timeout=120_000)

        page.get_by_role("link", name="Timetable", exact=True).first.click()
        page.get_by_role("heading", name="Hourly occupancy").wait_for()
        api = f"{origin}/api/backend/api"
        rooms = page.request.get(f"{api}/assets/rooms").json()
        room_id = rooms[0]["id"]
        date = "2025-05-12"
        slots = page.request.get(f"{api}/timetable", params={"roomId": room_id}).json()
        slot = next(item for item in slots if item["weekday"] == 1)
        conflict = page.request.post(f"{api}/timetable", data={**slot, "subject": "Conflicting lecture"})
        self.assertEqual(conflict.status, 409, conflict.text())
        occupancy = page.request.get(f"{api}/timetable/occupancy/{room_id}", params={"date": date}).json()
        active_hour = next(hour for hour in occupancy if hour["scheduled"] > 0)
        override = page.request.post(f"{api}/timetable/occupancy", data={
            "roomId": room_id, "hour": active_hour["hour"], "count": 5, "source": "override",
        })
        self.assertEqual(override.status, 200, override.text())
        updated = page.request.get(f"{api}/timetable/occupancy/{room_id}", params={"date": date}).json()
        self.assertEqual(next(hour for hour in updated if hour["hour"] == active_hour["hour"])["effective"], 5)
        campus_id = page.request.get(f"{api}/assets/campuses").json()[0]["id"]
        holiday_date = "2025-06-02"
        holiday = page.request.post(f"{api}/timetable/holidays", data={"campusId": campus_id, "date": holiday_date, "subject": "Campus holiday"})
        self.assertEqual(holiday.status, 200, holiday.text())
        self.assertEqual(len(holiday.json()), 27)
        closed = page.request.get(f"{api}/timetable/occupancy/{room_id}", params={"date": holiday_date}).json()
        self.assertTrue(all(hour["scheduled"] == 0 for hour in closed))
        csv = ("roomId,weekday,date,kind,subject,faculty,startMinute,endMinute,occupants\n"
               f"{room_id},1,{holiday_date},event,Special event,Faculty,570,615,24\n")
        uploaded = page.request.post(f"{api}/timetable/import", multipart={
            "file": {"name": "timetable.csv", "mimeType": "text/csv", "buffer": csv.encode()},
        })
        self.assertEqual(uploaded.status, 200, uploaded.text())
        event_hours = page.request.get(f"{api}/timetable/occupancy/{room_id}", params={"date": holiday_date}).json()
        self.assertEqual(sum(hour["scheduled"] > 0 for hour in event_hours), 2)
        recommendation = page.request.post(f"{api}/intelligence/recommendations", data={"roomId": room_id, "date": date})
        self.assertEqual(recommendation.status, 200, recommendation.text())
        row = recommendation.json()
        self.assertIn("synthetic fallback", row["weatherSource"])
        page.get_by_role("link", name="Digital Twin").click()
        page.get_by_role("heading", name="Building spatial view").wait_for()
        page.get_by_role("link", name="Recommendations", exact=True).click()
        page.get_by_label("Room", exact=True).select_option(room_id)
        page.get_by_role("button", name="Approve", exact=True).first.click()
        page.get_by_text("Recommendation approved.").wait_for()
        self.assertTrue(page.request.get(f"{api}/reports/recommendations/{row['id']}/pdf").body().startswith(b"%PDF"))
        self.assertIn(b"HVAC kWh", page.request.get(f"{api}/reports/recommendations/{row['id']}/csv").body())
        page.get_by_role("link", name="Anomaly Detection").click()
        page.get_by_label("Room", exact=True).select_option(room_id)
        page.get_by_role("button", name="Screen recent readings").click()
        page.get_by_text("Screened 168 hours", exact=False).wait_for(timeout=120_000)
        page.get_by_role("link", name="Notifications", exact=True).first.click()
        page.get_by_role("heading", name="Notification inbox").wait_for()
        page.get_by_role("button", name="Acknowledge").first.click()
        page.get_by_text("Notification updated.").wait_for()

        user = page.request.post(f"{api}/users", data={"email": "viewer@example.test", "displayName": "CI Viewer",
                                 "password": "CI-Only-Viewer-Password-1234", "role": "viewer"})
        self.assertEqual(user.status, 201, user.text())
        viewer = self.browser.new_context()
        try:
            unauthorized = viewer.request.get(f"{api}/assets/rooms")
            self.assertEqual(unauthorized.status, 401)
            login = viewer.request.post(f"{origin}/api/auth/login",
                                        data={"email": "viewer@example.test", "password": "CI-Only-Viewer-Password-1234"})
            self.assertEqual(login.status, 200, login.text())
            self.assertEqual(viewer.request.get(f"{api}/assets/rooms").status, 200)
            self.assertEqual(viewer.request.post(f"{api}/intelligence/recommendations", data={"roomId": room_id, "date": date}).status, 403)
            self.assertEqual(viewer.request.get(f"{api}/users").status, 403)
        finally:
            viewer.close()
        page.close()


if __name__ == "__main__":
    unittest.main()
