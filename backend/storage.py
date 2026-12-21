"""Repository helpers for persisted application state.

Domain tables are mapped in :mod:`backend.models`; this repository retains the
small named-state store used by the original demo's trained model and last run.
"""
import json

from sqlalchemy import select

from . import config, database
from .models import AppState

DB_URL = config.DATABASE_URL
DB_PATH = config.DATABASE_PATH
DB_KIND = config.DATABASE_KIND


def init() -> None:
    database.init_schema()


def check() -> None:
    database.check_connection()


def put(name: str, value: object) -> None:
    payload = json.dumps(value, allow_nan=False, separators=(",", ":"))
    with database.session_scope() as session:
        record = session.get(AppState, name)
        if record is None:
            session.add(AppState(name=name, payload=payload))
        else:
            record.payload = payload


def get(name: str):
    with database.session_scope() as session:
        record = session.scalar(select(AppState).where(AppState.name == name))
        return json.loads(record.payload) if record else None
