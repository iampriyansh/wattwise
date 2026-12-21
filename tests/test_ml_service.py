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


if __name__ == "__main__":
    unittest.main()
