import os
import unittest
from datetime import date, timedelta
from pathlib import Path
from uuid import uuid4

from playwright.sync_api import sync_playwright


class NextDashboardE2E(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.playwright = sync_playwright().start()
        cls.browser = cls.playwright.chromium.launch(
            headless=True, channel=os.environ.get("PLAYWRIGHT_CHANNEL")
        )

    @classmethod
    def tearDownClass(cls):
        cls.browser.close()
        cls.playwright.stop()

    def test_campus_operations_from_login_to_exports(self):
        page = self.browser.new_page(viewport={"width": 1440, "height": 1000})
        origin = os.environ.get("WATTWISE_BASE_URL", "http://127.0.0.1:3000").rstrip("/")
        page.goto(f"{origin}/dashboard")
        page.wait_for_url("**/login")
        page.get_by_label("Email").fill(os.environ["BOOTSTRAP_ADMIN_EMAIL"])
        page.get_by_label("Password").fill(os.environ["BOOTSTRAP_ADMIN_PASSWORD"])
        page.get_by_role("button", name="Sign in").click()
        page.wait_for_url("**/dashboard")
        page.get_by_role("link", name="Settings", exact=True).click()
        with page.expect_response(
            lambda response: response.url.endswith("/api/energy/demo") and response.request.method == "POST",
            timeout=120_000,
        ) as demo:
            page.get_by_role("button", name="Load demo campus").click()
        self.assertTrue(demo.value.ok, demo.value.text())
        campus_id = demo.value.json()["campusId"]
        page.get_by_text("Synthetic campus loaded.").wait_for(timeout=120_000)
        page.get_by_role("link", name="Campus Dashboard", exact=True).first.click()
        page.get_by_role("heading", name="Hourly demand forecast").wait_for()
        page.get_by_role("heading", name="Occupancy heatmap").wait_for()
        screenshot = Path("docs/current-screenshots/dashboard-test.png")
        screenshot.parent.mkdir(parents=True, exist_ok=True)
        page.screenshot(path=str(screenshot), full_page=True)

        suffix = uuid4().hex[:8]
        building_name = f"Smoke Test Hall {suffix}"
        page.get_by_role("link", name="Model Training").click()
        with page.expect_download() as sample:
            page.get_by_role("link", name="Download synthetic sample CSV").click()
        self.assertIn("next_indoor_c", sample.value.path().read_text(encoding="utf-8").splitlines()[0])
        page.get_by_role("link", name="Buildings", exact=True).click()
        page.get_by_role("button", name="Add building").click()
        page.get_by_label("Building name").fill(building_name)
        page.get_by_label("Building code").fill(f"TEST-{suffix}")
        page.get_by_label("Floor area (m2)").fill("2400")
        page.get_by_label("Occupancy capacity").fill("250")
        page.get_by_role("button", name="Save building").click()
        page.get_by_text("Saved building.", exact=True).wait_for()
        page.get_by_role("link", name="Scenario Simulator").click()
        building = page.get_by_role("combobox", name="Building", exact=True)
        option = building.locator("option", has_text=building_name)
        option.wait_for(state="attached")
        building_id = option.get_attribute("value")
        building.select_option(value=building_id)
        scenario_name = f"Smoke scenario {suffix}"
        page.get_by_label("Scenario name").fill(scenario_name)
        page.get_by_label("Outdoor peak temperature (C)").fill("38")
        page.get_by_label("Occupants").fill("100")
        with page.expect_response(
            lambda response: response.url.endswith("/api/scenarios") and response.request.method == "POST",
            timeout=120_000,
        ) as simulated:
            page.get_by_role("button", name="Optimize scenario").click()
        self.assertTrue(simulated.value.ok, simulated.value.text())
        page.get_by_text("Model: Python thermal digital twin.", exact=False).wait_for(timeout=120_000)
        scenario_id = simulated.value.json()["scenarioId"]
        scenario_row = page.get_by_role("row").filter(has_text=scenario_name)
        scenario_row.get_by_role("button", name="Approve scenario").click()
        scenario_row.get_by_role("button", name="Remove approval").wait_for()
        with page.expect_download() as exported:
            page.get_by_role("link", name="CSV", exact=True).click()
        self.assertIn(scenario_id, exported.value.path().read_text(encoding="utf-8"))

        page.get_by_role("link", name="Timetable", exact=True).first.click()
        page.get_by_role("heading", name="Hourly occupancy").wait_for()
        admin_api = self.playwright.request.new_context()
        self.addCleanup(admin_api.dispose)
        api_login = admin_api.post(f"{origin}/api/auth/login", data={
            "email": os.environ["BOOTSTRAP_ADMIN_EMAIL"],
            "password": os.environ["BOOTSTRAP_ADMIN_PASSWORD"],
        })
        self.assertTrue(api_login.ok, api_login.text())

        def get_json(url, **options):
            response = admin_api.get(url, **options)
            self.assertTrue(response.ok, response.text())
            return response.json()

        api = f"{origin}/api/backend/api"
        demo_buildings = get_json(f"{api}/buildings", params={"campusId": campus_id})
        demo_building = next(row for row in demo_buildings if row["campusId"] == campus_id and row["code"] == "DEMO-1")
        floors = get_json(f"{api}/assets/floors", params={"buildingId": demo_building["id"]})
        rooms = get_json(f"{api}/assets/rooms", params={"floorId": floors[0]["id"]})
        room_id = rooms[0]["id"]
        operating_date = "2025-05-12"
        slots = get_json(f"{api}/timetable", params={"roomId": room_id})
        slot = next(item for item in slots if item["weekday"] == 1)
        conflict = admin_api.post(f"{api}/timetable", data={**slot, "subject": "Conflicting lecture"})
        self.assertEqual(conflict.status, 409, conflict.text())
        occupancy = get_json(f"{api}/timetable/occupancy/{room_id}", params={"date": operating_date})
        active_hour = next(hour for hour in occupancy if hour["scheduled"] > 0)
        override = admin_api.post(f"{api}/timetable/occupancy", data={
            "roomId": room_id, "hour": active_hour["hour"], "count": 5, "source": "override",
        })
        self.assertEqual(override.status, 200, override.text())
        updated = get_json(f"{api}/timetable/occupancy/{room_id}", params={"date": operating_date})
        self.assertEqual(next(hour for hour in updated if hour["hour"] == active_hour["hour"])["effective"], 5)
        holiday_date = (date(2025, 6, 2) + timedelta(weeks=int(suffix, 16) % 2600)).isoformat()
        holiday = admin_api.post(f"{api}/timetable/holidays", data={"campusId": campus_id, "date": holiday_date, "subject": "Campus holiday"})
        self.assertEqual(holiday.status, 200, holiday.text())
        self.assertEqual(len(holiday.json()), 27)
        closed = get_json(f"{api}/timetable/occupancy/{room_id}", params={"date": holiday_date})
        self.assertTrue(all(hour["scheduled"] == 0 for hour in closed))
        csv = ("roomId,weekday,date,kind,subject,faculty,startMinute,endMinute,occupants\n"
               f"{room_id},1,{holiday_date},event,Special event,Faculty,570,615,24\n")
        uploaded = admin_api.post(f"{api}/timetable/import", multipart={
            "file": {"name": "timetable.csv", "mimeType": "text/csv", "buffer": csv.encode()},
        })
        self.assertEqual(uploaded.status, 200, uploaded.text())
        event_hours = get_json(f"{api}/timetable/occupancy/{room_id}", params={"date": holiday_date})
        self.assertEqual(sum(hour["scheduled"] > 0 for hour in event_hours), 2)
        recommendation = admin_api.post(f"{api}/intelligence/recommendations", data={"roomId": room_id, "date": operating_date})
        self.assertEqual(recommendation.status, 200, recommendation.text())
        row = recommendation.json()
        self.assertIn("synthetic fallback", row["weatherSource"])
        page.get_by_role("link", name="Digital Twin").click()
        page.get_by_role("heading", name="Building spatial view").wait_for()
        page.get_by_role("link", name="Recommendations", exact=True).click()
        page.get_by_role("heading", name="Room recommendations", exact=True).wait_for()
        page.get_by_role("combobox", name="Room", exact=True).select_option(room_id)
        with page.expect_response(
            lambda response: response.url.endswith(f"/intelligence/recommendations/{row['id']}")
            and response.request.method == "PATCH",
        ) as reviewed:
            page.get_by_role("button", name="Approve", exact=True).first.click()
        self.assertTrue(reviewed.value.ok, reviewed.value.text())
        page.get_by_text("Recommendation approved.").wait_for()
        self.assertTrue(admin_api.get(f"{api}/reports/recommendations/{row['id']}/pdf").body().startswith(b"%PDF"))
        self.assertIn(b"HVAC kWh", admin_api.get(f"{api}/reports/recommendations/{row['id']}/csv").body())
        page.get_by_role("link", name="Anomaly Detection").click()
        page.get_by_role("heading", name="Detected energy anomalies", exact=True).wait_for()
        page.get_by_role("combobox", name="Room", exact=True).select_option(room_id)
        page.get_by_role("button", name="Screen recent readings").click()
        page.get_by_text("Screened 168 hours", exact=False).wait_for(timeout=120_000)
        page.get_by_role("link", name="Notifications", exact=True).first.click()
        page.get_by_role("heading", name="Notification inbox").wait_for()
        page.get_by_role("button", name="Acknowledge").first.click()
        page.get_by_text("Notification updated.").wait_for()

        viewer_email = f"viewer-{suffix}@example.test"
        user = admin_api.post(f"{api}/users", data={"email": viewer_email, "displayName": "CI Viewer",
                                 "password": "CI-Only-Viewer-Password-1234", "role": "viewer"})
        self.assertEqual(user.status, 201, user.text())
        viewer = self.browser.new_context()
        try:
            unauthorized = viewer.request.get(f"{api}/assets/rooms")
            self.assertEqual(unauthorized.status, 401)
            login = viewer.request.post(f"{origin}/api/auth/login",
                                        data={"email": viewer_email, "password": "CI-Only-Viewer-Password-1234"})
            self.assertEqual(login.status, 200, login.text())
            self.assertEqual(viewer.request.get(f"{api}/assets/rooms").status, 200)
            self.assertEqual(viewer.request.post(f"{api}/intelligence/recommendations", data={"roomId": room_id, "date": operating_date}).status, 403)
            self.assertEqual(viewer.request.get(f"{api}/users").status, 403)
        finally:
            viewer.close()
        page.get_by_role("button", name="Sign out").click()
        page.wait_for_url("**/login")
        page.close()


if __name__ == "__main__":
    unittest.main()
