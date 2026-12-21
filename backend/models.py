"""Relational schema shared by SQLite development and PostgreSQL deployments."""
from datetime import datetime, timezone

from sqlalchemy import (
    Boolean, CheckConstraint, DateTime, Float, ForeignKey, Index, Integer,
    JSON, String, Text, UniqueConstraint,
)
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column, relationship


def utcnow() -> datetime:
    return datetime.now(timezone.utc)


class Base(DeclarativeBase):
    pass


class AppState(Base):
    """Compatibility key/value state used by the current trained-model cache."""
    __tablename__ = "records"

    name: Mapped[str] = mapped_column(String(100), primary_key=True)
    payload: Mapped[str] = mapped_column(Text, nullable=False)


class User(Base):
    __tablename__ = "users"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    email: Mapped[str] = mapped_column(String(320), unique=True, index=True, nullable=False)
    display_name: Mapped[str] = mapped_column(String(120), nullable=False)
    password_hash: Mapped[str] = mapped_column(String(255), nullable=False)
    role: Mapped[str] = mapped_column(String(24), nullable=False, default="viewer")
    is_active: Mapped[bool] = mapped_column(Boolean, nullable=False, default=True)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, nullable=False)
    __table_args__ = (CheckConstraint("role IN ('administrator','facility_manager','viewer')", name="ck_users_role"),)


class Campus(Base):
    __tablename__ = "campuses"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    name: Mapped[str] = mapped_column(String(160), unique=True, nullable=False)
    timezone: Mapped[str] = mapped_column(String(64), nullable=False, default="Asia/Kolkata")
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, nullable=False)
    buildings: Mapped[list["Building"]] = relationship(back_populates="campus", cascade="all, delete-orphan")


class Building(Base):
    __tablename__ = "buildings"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    campus_id: Mapped[int] = mapped_column(ForeignKey("campuses.id", ondelete="CASCADE"), nullable=False, index=True)
    code: Mapped[str] = mapped_column(String(40), nullable=False)
    name: Mapped[str] = mapped_column(String(160), nullable=False)
    category: Mapped[str] = mapped_column(String(48), nullable=False, default="academic")
    floor_area_m2: Mapped[float] = mapped_column(Float, nullable=False)
    floor_count: Mapped[int] = mapped_column(Integer, nullable=False, default=1)
    occupancy_capacity: Mapped[int] = mapped_column(Integer, nullable=False, default=0)
    open_hour: Mapped[int] = mapped_column(Integer, nullable=False, default=8)
    close_hour: Mapped[int] = mapped_column(Integer, nullable=False, default=18)
    hvac_capacity_kwh_per_hour: Mapped[float] = mapped_column(Float, nullable=False, default=55)
    lighting_capacity_kwh_per_hour: Mapped[float] = mapped_column(Float, nullable=False, default=10)
    tariff_per_kwh: Mapped[float] = mapped_column(Float, nullable=False, default=8)
    carbon_kg_per_kwh: Mapped[float] = mapped_column(Float, nullable=False, default=0.7)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, nullable=False)
    campus: Mapped[Campus] = relationship(back_populates="buildings")
    zones: Mapped[list["Zone"]] = relationship(back_populates="building", cascade="all, delete-orphan")
    meter_readings: Mapped[list["MeterReading"]] = relationship(back_populates="building", cascade="all, delete-orphan")
    model_versions: Mapped[list["ModelVersion"]] = relationship(back_populates="building", cascade="all, delete-orphan")
    scenarios: Mapped[list["SimulationScenario"]] = relationship(back_populates="building", cascade="all, delete-orphan")
    reports: Mapped[list["GeneratedReport"]] = relationship(back_populates="building", cascade="all, delete-orphan")
    __table_args__ = (
        UniqueConstraint("campus_id", "code", name="uq_buildings_campus_code"),
        CheckConstraint("floor_area_m2 > 0 AND floor_count > 0", name="ck_buildings_size"),
        CheckConstraint("occupancy_capacity >= 0", name="ck_buildings_occupancy"),
        CheckConstraint("open_hour >= 0 AND close_hour <= 24 AND open_hour < close_hour", name="ck_buildings_hours"),
        CheckConstraint("hvac_capacity_kwh_per_hour >= 0 AND lighting_capacity_kwh_per_hour >= 0", name="ck_buildings_capacity"),
    )


class Zone(Base):
    __tablename__ = "zones"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    building_id: Mapped[int] = mapped_column(ForeignKey("buildings.id", ondelete="CASCADE"), nullable=False, index=True)
    name: Mapped[str] = mapped_column(String(120), nullable=False)
    floor_number: Mapped[int] = mapped_column(Integer, nullable=False, default=1)
    floor_area_m2: Mapped[float] = mapped_column(Float, nullable=False)
    comfort_min_c: Mapped[float] = mapped_column(Float, nullable=False, default=22)
    comfort_max_c: Mapped[float] = mapped_column(Float, nullable=False, default=26)
    building: Mapped[Building] = relationship(back_populates="zones")
    occupancy_schedules: Mapped[list["OccupancySchedule"]] = relationship(back_populates="zone", cascade="all, delete-orphan")
    thermal_readings: Mapped[list["ThermalReading"]] = relationship(back_populates="zone", cascade="all, delete-orphan")
    __table_args__ = (
        UniqueConstraint("building_id", "name", name="uq_zones_building_name"),
        CheckConstraint("floor_area_m2 > 0", name="ck_zones_area"),
        CheckConstraint("comfort_min_c < comfort_max_c", name="ck_zones_comfort"),
    )


class OccupancySchedule(Base):
    __tablename__ = "occupancy_schedules"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    zone_id: Mapped[int] = mapped_column(ForeignKey("zones.id", ondelete="CASCADE"), nullable=False, index=True)
    weekday: Mapped[int] = mapped_column(Integer, nullable=False)
    start_hour: Mapped[int] = mapped_column(Integer, nullable=False)
    end_hour: Mapped[int] = mapped_column(Integer, nullable=False)
    expected_occupants: Mapped[int] = mapped_column(Integer, nullable=False)
    zone: Mapped[Zone] = relationship(back_populates="occupancy_schedules")
    __table_args__ = (
        CheckConstraint("weekday >= 0 AND weekday <= 6", name="ck_schedule_weekday"),
        CheckConstraint("start_hour >= 0 AND end_hour <= 24 AND start_hour < end_hour", name="ck_schedule_hours"),
        CheckConstraint("expected_occupants >= 0", name="ck_schedule_occupants"),
    )


class MeterReading(Base):
    __tablename__ = "meter_readings"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    building_id: Mapped[int] = mapped_column(ForeignKey("buildings.id", ondelete="CASCADE"), nullable=False, index=True)
    timestamp: Mapped[datetime] = mapped_column(DateTime(timezone=True), nullable=False, index=True)
    meter_type: Mapped[str] = mapped_column(String(32), nullable=False, default="electricity")
    energy_kwh: Mapped[float] = mapped_column(Float, nullable=False)
    source: Mapped[str] = mapped_column(String(80), nullable=False, default="user_upload")
    building: Mapped[Building] = relationship(back_populates="meter_readings")
    __table_args__ = (
        UniqueConstraint("building_id", "timestamp", "meter_type", name="uq_meter_building_timestamp_type"),
        CheckConstraint("energy_kwh >= 0", name="ck_meter_nonnegative"),
        Index("ix_meter_building_time", "building_id", "timestamp"),
    )


class WeatherReading(Base):
    __tablename__ = "weather_readings"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    site_id: Mapped[int] = mapped_column(Integer, nullable=False, index=True)
    timestamp: Mapped[datetime] = mapped_column(DateTime(timezone=True), nullable=False, index=True)
    outdoor_temperature_c: Mapped[float] = mapped_column(Float, nullable=False)
    source: Mapped[str] = mapped_column(String(80), nullable=False, default="user_upload")
    __table_args__ = (UniqueConstraint("site_id", "timestamp", name="uq_weather_site_timestamp"),)


class ThermalReading(Base):
    __tablename__ = "thermal_readings"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    zone_id: Mapped[int] = mapped_column(ForeignKey("zones.id", ondelete="CASCADE"), nullable=False, index=True)
    timestamp: Mapped[datetime] = mapped_column(DateTime(timezone=True), nullable=False, index=True)
    indoor_temperature_c: Mapped[float] = mapped_column(Float, nullable=False)
    outdoor_temperature_c: Mapped[float] = mapped_column(Float, nullable=False)
    occupants: Mapped[int] = mapped_column(Integer, nullable=False)
    hvac_energy_kwh: Mapped[float] = mapped_column(Float, nullable=False)
    lighting_energy_kwh: Mapped[float] = mapped_column(Float, nullable=False)
    total_energy_kwh: Mapped[float] = mapped_column(Float, nullable=False)
    next_indoor_temperature_c: Mapped[float] = mapped_column(Float, nullable=False)
    source: Mapped[str] = mapped_column(String(80), nullable=False, default="user_upload")
    zone: Mapped[Zone] = relationship(back_populates="thermal_readings")
    __table_args__ = (
        UniqueConstraint("zone_id", "timestamp", name="uq_thermal_zone_timestamp"),
        CheckConstraint("occupants >= 0 AND hvac_energy_kwh >= 0 AND lighting_energy_kwh >= 0 AND total_energy_kwh >= 0", name="ck_thermal_nonnegative"),
    )


class ModelVersion(Base):
    __tablename__ = "model_versions"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    building_id: Mapped[int | None] = mapped_column(ForeignKey("buildings.id", ondelete="CASCADE"), nullable=True, index=True)
    model_type: Mapped[str] = mapped_column(String(48), nullable=False)
    algorithm: Mapped[str] = mapped_column(String(100), nullable=False)
    dataset_source: Mapped[str] = mapped_column(String(160), nullable=False)
    training_rows: Mapped[int] = mapped_column(Integer, nullable=False)
    holdout_rows: Mapped[int] = mapped_column(Integer, nullable=False)
    metrics: Mapped[dict] = mapped_column(JSON, nullable=False)
    feature_importance: Mapped[dict] = mapped_column(JSON, nullable=False, default=dict)
    artifact_uri: Mapped[str | None] = mapped_column(String(500), nullable=True)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, nullable=False)
    building: Mapped[Building | None] = relationship(back_populates="model_versions")


class SimulationScenario(Base):
    __tablename__ = "simulation_scenarios"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    building_id: Mapped[int | None] = mapped_column(ForeignKey("buildings.id", ondelete="SET NULL"), nullable=True, index=True)
    created_by: Mapped[int | None] = mapped_column(ForeignKey("users.id", ondelete="SET NULL"), nullable=True, index=True)
    name: Mapped[str] = mapped_column(String(160), nullable=False)
    inputs: Mapped[dict] = mapped_column(JSON, nullable=False)
    result: Mapped[dict] = mapped_column(JSON, nullable=False)
    is_approved: Mapped[bool] = mapped_column(Boolean, nullable=False, default=False)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, nullable=False)
    building: Mapped[Building | None] = relationship(back_populates="scenarios")
    optimization: Mapped["OptimizationResult | None"] = relationship(back_populates="scenario", cascade="all, delete-orphan", uselist=False)


class OptimizationResult(Base):
    __tablename__ = "optimization_results"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    scenario_id: Mapped[int] = mapped_column(ForeignKey("simulation_scenarios.id", ondelete="CASCADE"), unique=True, nullable=False)
    recommended_setpoint_c: Mapped[float] = mapped_column(Float, nullable=False)
    hvac_start_hour: Mapped[int] = mapped_column(Integer, nullable=False)
    hvac_end_hour: Mapped[int] = mapped_column(Integer, nullable=False)
    lighting_policy: Mapped[str] = mapped_column(String(80), nullable=False)
    baseline_energy_kwh: Mapped[float] = mapped_column(Float, nullable=False)
    optimized_energy_kwh: Mapped[float] = mapped_column(Float, nullable=False)
    comfort_violation_hours: Mapped[int] = mapped_column(Integer, nullable=False)
    details: Mapped[dict] = mapped_column(JSON, nullable=False)
    scenario: Mapped[SimulationScenario] = relationship(back_populates="optimization")


class GeneratedReport(Base):
    __tablename__ = "generated_reports"

    id: Mapped[int] = mapped_column(Integer, primary_key=True)
    building_id: Mapped[int | None] = mapped_column(ForeignKey("buildings.id", ondelete="SET NULL"), nullable=True, index=True)
    created_by: Mapped[int | None] = mapped_column(ForeignKey("users.id", ondelete="SET NULL"), nullable=True, index=True)
    report_type: Mapped[str] = mapped_column(String(48), nullable=False)
    period_start: Mapped[datetime] = mapped_column(DateTime(timezone=True), nullable=False)
    period_end: Mapped[datetime] = mapped_column(DateTime(timezone=True), nullable=False)
    metrics: Mapped[dict] = mapped_column(JSON, nullable=False)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow, nullable=False)
    building: Mapped[Building | None] = relationship(back_populates="reports")
    __table_args__ = (CheckConstraint("period_start <= period_end", name="ck_report_period"),)
