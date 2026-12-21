"""Environment-backed application settings."""
import os
import secrets
from pathlib import Path


def csv_setting(name: str) -> tuple[str, ...]:
    return tuple(value.strip() for value in os.environ.get(name, "").split(",") if value.strip())


DATABASE_URL = os.environ.get("DATABASE_URL", "").strip()
if DATABASE_URL and not DATABASE_URL.startswith(("postgresql://", "postgres://", "postgresql+psycopg://")):
    raise RuntimeError("DATABASE_URL must be a PostgreSQL URI, or unset for local SQLite.")

DATABASE_KIND = "postgresql" if DATABASE_URL else "sqlite"
DATABASE_PATH = Path(os.environ.get(
    "WATTWISE_DB",
    str(Path(__file__).resolve().parent.parent / "data" / "wattwise.sqlite3"),
)).expanduser().resolve()

CORS_ORIGINS = csv_setting("CORS_ORIGINS")
ALLOWED_HOSTS = csv_setting("ALLOWED_HOSTS")
APP_ENV = os.environ.get("APP_ENV", "development").strip().lower()
UPLOADS_DISABLED = os.environ.get("WATTWISE_DISABLE_UPLOADS", "false").strip().lower() in {"1", "true", "yes"}
AUTH_ENABLED = os.environ.get("AUTH_ENABLED", "false").strip().lower() in {"1", "true", "yes"}
ALLOW_REGISTRATION = os.environ.get("ALLOW_REGISTRATION", "true" if APP_ENV != "production" else "false").strip().lower() in {"1", "true", "yes"}
JWT_SECRET_KEY = os.environ.get("JWT_SECRET_KEY", "")
if AUTH_ENABLED and APP_ENV == "production" and len(JWT_SECRET_KEY) < 32:
    raise RuntimeError("Set JWT_SECRET_KEY to at least 32 characters when production authentication is enabled.")
if not JWT_SECRET_KEY:
    JWT_SECRET_KEY = secrets.token_urlsafe(48)
ACCESS_TOKEN_EXPIRE_MINUTES = int(os.environ.get("ACCESS_TOKEN_EXPIRE_MINUTES", "30"))
BOOTSTRAP_ADMIN_EMAIL = os.environ.get("BOOTSTRAP_ADMIN_EMAIL", "").strip().lower()
BOOTSTRAP_ADMIN_PASSWORD = os.environ.get("BOOTSTRAP_ADMIN_PASSWORD", "")
if not 5 <= ACCESS_TOKEN_EXPIRE_MINUTES <= 1440:
    raise RuntimeError("ACCESS_TOKEN_EXPIRE_MINUTES must be between 5 and 1440.")
if AUTH_ENABLED and APP_ENV == "production" and not (BOOTSTRAP_ADMIN_EMAIL and BOOTSTRAP_ADMIN_PASSWORD):
    raise RuntimeError("Set BOOTSTRAP_ADMIN_EMAIL and BOOTSTRAP_ADMIN_PASSWORD for the initial production administrator.")
