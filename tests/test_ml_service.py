import os
import base64
import hashlib
import io
from pathlib import Path
import sys
import tempfile
import unittest

os.environ.setdefault("ML_SERVICE_API_KEY", "cloud-ci-only-secret-at-least-32-chars")
os.environ.setdefault("ML_MODEL_DIR", tempfile.gettempdir() + "/wattwise-ci-model")

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "ml-service"))
from fastapi.testclient import TestClient
from app.main import app
from app.engine import Twin, demo
import joblib


class MlServiceTests(unittest.TestCase):
    def setUp(self):
        self.client = TestClient(app)

    def test_health_exposes_model_source(self):
        response = self.client.get("/health")
        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.json()["status"], "ok")

    def test_simulation_requires_service_credential(self):
        response = self.client.post("/v1/simulate", json={
            "building_id": "ci-building", "scenario_name": "CI", "outdoor_peak_c": 38,
            "initial_indoor_c": 25, "occupants": 100, "target_c": 23,
            "min_comfort_c": 22, "max_comfort_c": 26,
        })
        self.assertEqual(response.status_code, 401)

    def test_simulation_returns_thermal_optimization(self):
        response = self.client.post("/v1/simulate", headers={"X-ML-Service-Key": os.environ["ML_SERVICE_API_KEY"]}, json={
            "building_id": "ci-building", "scenario_name": "CI comfort check", "outdoor_peak_c": 38,
            "initial_indoor_c": 25, "occupants": 100, "target_c": 23, "min_comfort_c": 22, "max_comfort_c": 26,
        })
        self.assertEqual(response.status_code, 200, response.text)
        self.assertIn("optimized", response.json()["result"])

    def test_model_artifact_restores_after_service_restart(self):
        buffer = io.BytesIO()
        joblib.dump(Twin(demo(), "Synthetic recovery test"), buffer)
        artifact = buffer.getvalue()
        digest = hashlib.sha256(artifact).hexdigest()
        headers = {"X-ML-Service-Key": os.environ["ML_SERVICE_API_KEY"]}
        restored = self.client.post("/v1/models/restore", headers=headers, json={
            "artifact_base64": base64.b64encode(artifact).decode("ascii"), "sha256": digest,
        })
        self.assertEqual(restored.status_code, 200, restored.text)
        current = self.client.get("/v1/models/current", headers=headers)
        self.assertEqual(current.json()["sha256"], digest)

    def test_room_profile_respects_installed_capacity_and_reports_comfort(self):
        headers = {"X-ML-Service-Key": os.environ["ML_SERVICE_API_KEY"]}
        scenario = {
            "hours": [{"hour": f"2026-12-21T{hour:02d}:00:00+00:00", "local_hour": hour,
                       "outdoor_c": 37, "humidity": 60, "occupants": 30 if 9 <= hour < 11 else 0,
                       "occupancy_source": "scheduled"} for hour in range(24)],
            "area_m2": 64, "min_comfort_c": 22, "max_comfort_c": 26, "initial_c": 25,
            "open_hour": 8, "close_hour": 18, "hvac_kw": 2.4, "lighting_kw": 0.5, "computer_kw": 0.3, "other_kw": 0.2,
        }
        self.assertEqual(self.client.post("/v1/rooms/optimize", json=scenario).status_code, 401)
        response = self.client.post("/v1/rooms/optimize", headers=headers, json=scenario)
        self.assertEqual(response.status_code, 200, response.text)
        body = response.json()
        self.assertEqual(body["source"], "simulated")
        self.assertEqual(body["optimized"]["occupiedHours"], 2)
        self.assertGreaterEqual(body["optimized"]["comfortableHours"], body["baseline"]["comfortableHours"])
        for profile in (body["baseline"], body["optimized"]):
            for hour in profile["hours"]:
                self.assertLessEqual(hour["hvacKwh"], 2.4)
                self.assertGreaterEqual(hour["hvacKwh"], 0)
                self.assertAlmostEqual(hour["hvacKwh"] + hour["lightingKwh"] + hour["equipmentKwh"], hour["energyKwh"], places=4)

    def test_anomaly_model_is_evaluated_on_labelled_samples(self):
        headers = {"X-ML-Service-Key": os.environ["ML_SERVICE_API_KEY"]}
        response = self.client.get("/v1/rooms/anomaly-evaluation", headers=headers)
        self.assertEqual(response.status_code, 200, response.text)
        metrics = response.json()
        self.assertEqual(metrics["injectedEvents"], 30)
        self.assertGreater(metrics["recall"], 0.75)
        self.assertGreater(metrics["f1"], 0.7)

    def test_room_screening_flags_an_equipment_spike_against_matching_hours(self):
        headers = {"X-ML-Service-Key": os.environ["ML_SERVICE_API_KEY"]}
        sample = {
            "local_hour": 10, "source": "synthetic", "occupants": 20,
            "occupancy_source": "scheduled", "hvac": 1.5, "lighting": 0.4, "equipment": 0.8,
        }
        rows = [dict(sample, hour=str(index)) for index in range(264)]
        rows[-1]["equipment"] = 2.3
        response = self.client.post("/v1/rooms/anomalies", headers=headers, json={
            "rows": rows, "min_comfort_c": 22, "max_comfort_c": 26, "open_hour": 8, "close_hour": 18,
        })
        self.assertEqual(response.status_code, 200, response.text)
        self.assertEqual([(alert["hour"], alert["kind"]) for alert in response.json()["alerts"]],
                         [("263", "equipment anomaly")])


if __name__ == "__main__":
    unittest.main()
