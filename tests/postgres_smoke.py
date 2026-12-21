"""Manual PostgreSQL API smoke check. Set DATABASE_URL before running this file."""
import os
import sys
from pathlib import Path
import unittest

if not os.environ.get("DATABASE_URL"):
    raise SystemExit("Set DATABASE_URL to a disposable test PostgreSQL database first.")

from fastapi.testclient import TestClient
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from backend.main import app


class PostgreSQLSmoke(unittest.TestCase):
    def test_database_health_and_round_trip(self):
        with TestClient(app) as client:
            health = client.get("/api/health")
            self.assertEqual(health.status_code, 200)
            self.assertEqual(health.json()["database"], "postgresql")
            self.assertTrue(health.json()["database_ready"])
            result = client.post("/api/simulate", json={})
            self.assertEqual(result.status_code, 200, result.text)
            saved = client.get("/api/last-run")
            self.assertEqual(saved.status_code, 200)
            self.assertEqual(saved.json()["result"], result.json())


if __name__ == "__main__":
    unittest.main()
