"""Create application state, identity, building, meter, model, scenario, and report tables."""
from alembic import op
import sqlalchemy as sa

revision = "0001_initial_schema"
down_revision = None
branch_labels = None
depends_on = None


def upgrade() -> None:
    bind = op.get_bind()
    inspector = sa.inspect(bind)
    required_tables = {
        "records", "users", "campuses", "buildings", "zones", "occupancy_schedules",
        "meter_readings", "weather_readings", "thermal_readings", "model_versions",
        "simulation_scenarios", "optimization_results", "generated_reports",
    }
    if required_tables.issubset(set(inspector.get_table_names())):
        return
    if "records" not in inspector.get_table_names():
        op.create_table(
            "records",
            sa.Column("name", sa.String(100), primary_key=True),
            sa.Column("payload", sa.Text(), nullable=False),
        )
    op.create_table(
        "users",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("email", sa.String(320), nullable=False),
        sa.Column("display_name", sa.String(120), nullable=False),
        sa.Column("password_hash", sa.String(255), nullable=False),
        sa.Column("role", sa.String(24), nullable=False),
        sa.Column("is_active", sa.Boolean(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), nullable=False),
        sa.CheckConstraint("role IN ('administrator','facility_manager','viewer')", name="ck_users_role"),
    )
    op.create_index("ix_users_email", "users", ["email"], unique=True)
    op.create_table(
        "campuses",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("name", sa.String(160), nullable=False, unique=True),
        sa.Column("timezone", sa.String(64), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), nullable=False),
    )
    op.create_table(
        "buildings",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("campus_id", sa.Integer(), sa.ForeignKey("campuses.id", ondelete="CASCADE"), nullable=False),
        sa.Column("code", sa.String(40), nullable=False),
        sa.Column("name", sa.String(160), nullable=False),
        sa.Column("category", sa.String(48), nullable=False),
        sa.Column("floor_area_m2", sa.Float(), nullable=False),
        sa.Column("floor_count", sa.Integer(), nullable=False),
        sa.Column("occupancy_capacity", sa.Integer(), nullable=False),
        sa.Column("open_hour", sa.Integer(), nullable=False),
        sa.Column("close_hour", sa.Integer(), nullable=False),
        sa.Column("hvac_capacity_kwh_per_hour", sa.Float(), nullable=False),
        sa.Column("lighting_capacity_kwh_per_hour", sa.Float(), nullable=False),
        sa.Column("tariff_per_kwh", sa.Float(), nullable=False),
        sa.Column("carbon_kg_per_kwh", sa.Float(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), nullable=False),
        sa.UniqueConstraint("campus_id", "code", name="uq_buildings_campus_code"),
        sa.CheckConstraint("floor_area_m2 > 0 AND floor_count > 0", name="ck_buildings_size"),
        sa.CheckConstraint("occupancy_capacity >= 0", name="ck_buildings_occupancy"),
        sa.CheckConstraint("open_hour >= 0 AND close_hour <= 24 AND open_hour < close_hour", name="ck_buildings_hours"),
        sa.CheckConstraint("hvac_capacity_kwh_per_hour >= 0 AND lighting_capacity_kwh_per_hour >= 0", name="ck_buildings_capacity"),
    )
    op.create_index("ix_buildings_campus_id", "buildings", ["campus_id"])
    op.create_table(
        "zones",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("building_id", sa.Integer(), sa.ForeignKey("buildings.id", ondelete="CASCADE"), nullable=False),
        sa.Column("name", sa.String(120), nullable=False),
        sa.Column("floor_number", sa.Integer(), nullable=False),
        sa.Column("floor_area_m2", sa.Float(), nullable=False),
        sa.Column("comfort_min_c", sa.Float(), nullable=False),
        sa.Column("comfort_max_c", sa.Float(), nullable=False),
        sa.UniqueConstraint("building_id", "name", name="uq_zones_building_name"),
        sa.CheckConstraint("floor_area_m2 > 0", name="ck_zones_area"),
        sa.CheckConstraint("comfort_min_c < comfort_max_c", name="ck_zones_comfort"),
    )
    op.create_index("ix_zones_building_id", "zones", ["building_id"])
    op.create_table(
        "occupancy_schedules",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("zone_id", sa.Integer(), sa.ForeignKey("zones.id", ondelete="CASCADE"), nullable=False),
        sa.Column("weekday", sa.Integer(), nullable=False),
        sa.Column("start_hour", sa.Integer(), nullable=False),
        sa.Column("end_hour", sa.Integer(), nullable=False),
        sa.Column("expected_occupants", sa.Integer(), nullable=False),
        sa.CheckConstraint("weekday >= 0 AND weekday <= 6", name="ck_schedule_weekday"),
        sa.CheckConstraint("start_hour >= 0 AND end_hour <= 24 AND start_hour < end_hour", name="ck_schedule_hours"),
        sa.CheckConstraint("expected_occupants >= 0", name="ck_schedule_occupants"),
    )
    op.create_index("ix_occupancy_schedules_zone_id", "occupancy_schedules", ["zone_id"])
    op.create_table(
        "meter_readings",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("building_id", sa.Integer(), sa.ForeignKey("buildings.id", ondelete="CASCADE"), nullable=False),
        sa.Column("timestamp", sa.DateTime(timezone=True), nullable=False),
        sa.Column("meter_type", sa.String(32), nullable=False),
        sa.Column("energy_kwh", sa.Float(), nullable=False),
        sa.Column("source", sa.String(80), nullable=False),
        sa.UniqueConstraint("building_id", "timestamp", "meter_type", name="uq_meter_building_timestamp_type"),
        sa.CheckConstraint("energy_kwh >= 0", name="ck_meter_nonnegative"),
    )
    op.create_index("ix_meter_readings_building_id", "meter_readings", ["building_id"])
    op.create_index("ix_meter_readings_timestamp", "meter_readings", ["timestamp"])
    op.create_index("ix_meter_building_time", "meter_readings", ["building_id", "timestamp"])
    op.create_table(
        "weather_readings",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("site_id", sa.Integer(), nullable=False),
        sa.Column("timestamp", sa.DateTime(timezone=True), nullable=False),
        sa.Column("outdoor_temperature_c", sa.Float(), nullable=False),
        sa.Column("source", sa.String(80), nullable=False),
        sa.UniqueConstraint("site_id", "timestamp", name="uq_weather_site_timestamp"),
    )
    op.create_index("ix_weather_readings_site_id", "weather_readings", ["site_id"])
    op.create_index("ix_weather_readings_timestamp", "weather_readings", ["timestamp"])
    op.create_table(
        "thermal_readings",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("zone_id", sa.Integer(), sa.ForeignKey("zones.id", ondelete="CASCADE"), nullable=False),
        sa.Column("timestamp", sa.DateTime(timezone=True), nullable=False),
        sa.Column("indoor_temperature_c", sa.Float(), nullable=False),
        sa.Column("outdoor_temperature_c", sa.Float(), nullable=False),
        sa.Column("occupants", sa.Integer(), nullable=False),
        sa.Column("hvac_energy_kwh", sa.Float(), nullable=False),
        sa.Column("lighting_energy_kwh", sa.Float(), nullable=False),
        sa.Column("total_energy_kwh", sa.Float(), nullable=False),
        sa.Column("next_indoor_temperature_c", sa.Float(), nullable=False),
        sa.Column("source", sa.String(80), nullable=False),
        sa.UniqueConstraint("zone_id", "timestamp", name="uq_thermal_zone_timestamp"),
        sa.CheckConstraint("occupants >= 0 AND hvac_energy_kwh >= 0 AND lighting_energy_kwh >= 0 AND total_energy_kwh >= 0", name="ck_thermal_nonnegative"),
    )
    op.create_index("ix_thermal_readings_zone_id", "thermal_readings", ["zone_id"])
    op.create_index("ix_thermal_readings_timestamp", "thermal_readings", ["timestamp"])
    op.create_table(
        "model_versions",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("building_id", sa.Integer(), sa.ForeignKey("buildings.id", ondelete="CASCADE"), nullable=True),
        sa.Column("model_type", sa.String(48), nullable=False),
        sa.Column("algorithm", sa.String(100), nullable=False),
        sa.Column("dataset_source", sa.String(160), nullable=False),
        sa.Column("training_rows", sa.Integer(), nullable=False),
        sa.Column("holdout_rows", sa.Integer(), nullable=False),
        sa.Column("metrics", sa.JSON(), nullable=False),
        sa.Column("feature_importance", sa.JSON(), nullable=False),
        sa.Column("artifact_uri", sa.String(500), nullable=True),
        sa.Column("created_at", sa.DateTime(timezone=True), nullable=False),
    )
    op.create_index("ix_model_versions_building_id", "model_versions", ["building_id"])
    op.create_table(
        "simulation_scenarios",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("building_id", sa.Integer(), sa.ForeignKey("buildings.id", ondelete="SET NULL"), nullable=True),
        sa.Column("created_by", sa.Integer(), sa.ForeignKey("users.id", ondelete="SET NULL"), nullable=True),
        sa.Column("name", sa.String(160), nullable=False),
        sa.Column("inputs", sa.JSON(), nullable=False),
        sa.Column("result", sa.JSON(), nullable=False),
        sa.Column("is_approved", sa.Boolean(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), nullable=False),
    )
    op.create_index("ix_simulation_scenarios_building_id", "simulation_scenarios", ["building_id"])
    op.create_index("ix_simulation_scenarios_created_by", "simulation_scenarios", ["created_by"])
    op.create_table(
        "optimization_results",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("scenario_id", sa.Integer(), sa.ForeignKey("simulation_scenarios.id", ondelete="CASCADE"), nullable=False, unique=True),
        sa.Column("recommended_setpoint_c", sa.Float(), nullable=False),
        sa.Column("hvac_start_hour", sa.Integer(), nullable=False),
        sa.Column("hvac_end_hour", sa.Integer(), nullable=False),
        sa.Column("lighting_policy", sa.String(80), nullable=False),
        sa.Column("baseline_energy_kwh", sa.Float(), nullable=False),
        sa.Column("optimized_energy_kwh", sa.Float(), nullable=False),
        sa.Column("comfort_violation_hours", sa.Integer(), nullable=False),
        sa.Column("details", sa.JSON(), nullable=False),
    )
    op.create_table(
        "generated_reports",
        sa.Column("id", sa.Integer(), primary_key=True),
        sa.Column("building_id", sa.Integer(), sa.ForeignKey("buildings.id", ondelete="SET NULL"), nullable=True),
        sa.Column("created_by", sa.Integer(), sa.ForeignKey("users.id", ondelete="SET NULL"), nullable=True),
        sa.Column("report_type", sa.String(48), nullable=False),
        sa.Column("period_start", sa.DateTime(timezone=True), nullable=False),
        sa.Column("period_end", sa.DateTime(timezone=True), nullable=False),
        sa.Column("metrics", sa.JSON(), nullable=False),
        sa.Column("created_at", sa.DateTime(timezone=True), nullable=False),
        sa.CheckConstraint("period_start <= period_end", name="ck_report_period"),
    )
    op.create_index("ix_generated_reports_building_id", "generated_reports", ["building_id"])
    op.create_index("ix_generated_reports_created_by", "generated_reports", ["created_by"])


def downgrade() -> None:
    for table in (
        "generated_reports", "optimization_results", "simulation_scenarios", "model_versions",
        "thermal_readings", "weather_readings", "meter_readings", "occupancy_schedules",
        "zones", "buildings", "campuses", "users", "records",
    ):
        op.drop_table(table)
