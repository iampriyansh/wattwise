"""Verify public-demo mode rejects thermal and ASHRAE uploads."""
import os
import tempfile
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
temp = tempfile.TemporaryDirectory()
os.environ["WATTWISE_DB"] = str(Path(temp.name) / "readonly.sqlite3")
os.environ.pop("DATABASE_URL", None)
os.environ["WATTWISE_DISABLE_UPLOADS"] = "true"

from fastapi.testclient import TestClient
from backend.main import app


def main():
    with TestClient(app) as client:
        thermal = client.post("/api/train", content=b"not parsed in read-only mode")
        meter = client.post("/api/ashrae", json={"train_b64":"","weather_b64":"","building_id":1,"site_id":1})
        assert thermal.status_code == 403, thermal.text
        assert meter.status_code == 403, meter.text
        assert client.get("/api/health").json()["database_ready"] is True
    print("Read-only public-demo checks passed.")


if __name__ == "__main__":
    main()
