"""Isolated auth and role smoke check for the GitHub Actions backend job."""
import os
import tempfile
from pathlib import Path

temp = tempfile.TemporaryDirectory()
os.environ["WATTWISE_DB"] = str(Path(temp.name) / "auth.sqlite3")
os.environ.pop("DATABASE_URL", None)
os.environ["AUTH_ENABLED"] = "true"
os.environ["APP_ENV"] = "test"
os.environ["ALLOW_REGISTRATION"] = "true"
os.environ["JWT_SECRET_KEY"] = "ci-auth-secret-key-with-more-than-32-characters"
os.environ["BOOTSTRAP_ADMIN_EMAIL"] = "admin@example.edu"
os.environ["BOOTSTRAP_ADMIN_PASSWORD"] = "ValidLongAdminPassphrase123!"

from fastapi.testclient import TestClient
from backend.main import app


def token(client: TestClient, email: str, password: str) -> str:
    response = client.post("/api/auth/login", data={"username": email, "password": password})
    assert response.status_code == 200, response.text
    return response.json()["access_token"]


def main():
    with TestClient(app) as client:
        assert client.get("/api/model").status_code == 401
        viewer_signup = client.post("/api/auth/register", json={
            "email": "viewer@example.edu", "display_name": "Campus Viewer",
            "password": "ValidLongViewerPassphrase123!", "role": "administrator",
        })
        assert viewer_signup.status_code == 201, viewer_signup.text
        assert viewer_signup.json()["role"] == "viewer", "public registration must not grant elevated roles"
        viewer_headers = {"Authorization": "Bearer " + token(client, "viewer@example.edu", "ValidLongViewerPassphrase123!")}
        assert client.get("/api/model", headers=viewer_headers).status_code == 200
        assert client.post("/api/simulate", json={}, headers=viewer_headers).status_code == 403
        assert client.get("/api/users", headers=viewer_headers).status_code == 403

        admin_headers = {"Authorization": "Bearer " + token(client, "admin@example.edu", "ValidLongAdminPassphrase123!")}
        campus = client.post("/api/campuses", json={"name": "MUIT Campus"}, headers=admin_headers)
        assert campus.status_code == 201, campus.text
        building = client.post("/api/buildings", json={
            "campus_id": campus.json()["id"], "code": "LIB", "name": "Library",
            "category": "library", "floor_area_m2": 2500, "floor_count": 3,
            "occupancy_capacity": 400,
        }, headers=admin_headers)
        assert building.status_code == 201, building.text
        assert client.get("/api/buildings", headers=viewer_headers).json()[0]["code"] == "LIB"
        facility_update = client.patch(f"/api/users/{viewer_signup.json()['id']}/role", json={"role": "facility_manager"}, headers=admin_headers)
        assert facility_update.status_code == 200, facility_update.text
        facility_headers = {"Authorization": "Bearer " + token(client, "viewer@example.edu", "ValidLongViewerPassphrase123!")}
        assert client.post("/api/simulate", json={}, headers=facility_headers).status_code == 200
    print("Authentication, RBAC, campus, building, and simulation checks passed.")


if __name__ == "__main__":
    main()
