"""SQLAlchemy engine, sessions, schema initialization, and readiness checks."""
from collections.abc import Iterator
from contextlib import contextmanager

from sqlalchemy import Engine, create_engine, event, text
from sqlalchemy.engine import URL, make_url
from sqlalchemy.orm import Session, sessionmaker

from . import config
from .models import Base


if config.DATABASE_URL:
    parsed_url = make_url(config.DATABASE_URL)
    if parsed_url.drivername in {"postgres", "postgresql"}:
        parsed_url = parsed_url.set(drivername="postgresql+psycopg")
    engine: Engine = create_engine(
        parsed_url,
        pool_pre_ping=True,
        pool_size=5,
        max_overflow=10,
        pool_recycle=1800,
        connect_args={"connect_timeout": 5},
    )
else:
    config.DATABASE_PATH.parent.mkdir(parents=True, exist_ok=True)
    sqlite_url = URL.create("sqlite+pysqlite", database=str(config.DATABASE_PATH))
    engine = create_engine(
        sqlite_url,
        connect_args={"check_same_thread": False, "timeout": 30},
        pool_pre_ping=True,
    )

SessionLocal = sessionmaker(bind=engine, autoflush=False, expire_on_commit=False)


if not config.DATABASE_URL:
    @event.listens_for(engine, "connect")
    def configure_sqlite(dbapi_connection, _connection_record) -> None:
        cursor = dbapi_connection.cursor()
        cursor.execute("PRAGMA foreign_keys=ON")
        cursor.execute("PRAGMA busy_timeout=30000")
        cursor.close()


@contextmanager
def session_scope() -> Iterator[Session]:
    with SessionLocal() as session:
        try:
            yield session
            session.commit()
        except Exception:
            session.rollback()
            raise


def get_session() -> Iterator[Session]:
    with SessionLocal() as session:
        yield session


def init_schema() -> None:
    if not config.DATABASE_URL:
        with engine.connect() as connection:
            connection.exec_driver_sql("PRAGMA journal_mode=WAL")
    Base.metadata.create_all(bind=engine)


def check_connection() -> None:
    with engine.connect() as connection:
        connection.execute(text("SELECT 1"))
