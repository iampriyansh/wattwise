from typing import Literal
from datetime import datetime

from pydantic import BaseModel, ConfigDict, Field, model_validator

RoleName = Literal["administrator", "facility_manager", "viewer"]


class UserCreate(BaseModel):
    email: str = Field(min_length=5, max_length=320, pattern=r"^[^@\s]+@[^@\s]+\.[^@\s]+$")
    display_name: str = Field(min_length=1, max_length=120)
    password: str = Field(min_length=12, max_length=128)
    role: RoleName = "viewer"


class UserPublic(BaseModel):
    model_config = ConfigDict(from_attributes=True)
    id: int
    email: str
    display_name: str
    role: RoleName
    is_active: bool


class TokenResponse(BaseModel):
    access_token: str
    token_type: Literal["bearer"] = "bearer"


class RoleUpdate(BaseModel):
    role: RoleName


class CampusCreate(BaseModel):
    name: str = Field(min_length=2, max_length=160)
    timezone: str = Field(default="Asia/Kolkata", min_length=3, max_length=64)


class CampusPublic(BaseModel):
    model_config = ConfigDict(from_attributes=True)
    id: int
    name: str
    timezone: str


class BuildingCreate(BaseModel):
    campus_id: int = Field(gt=0)
    code: str = Field(min_length=1, max_length=40)
    name: str = Field(min_length=2, max_length=160)
    category: str = Field(default="academic", min_length=2, max_length=48)
    floor_area_m2: float = Field(gt=0, le=1_000_000)
    floor_count: int = Field(default=1, ge=1, le=250)
    occupancy_capacity: int = Field(default=0, ge=0, le=100_000)
    open_hour: int = Field(default=8, ge=0, le=23)
    close_hour: int = Field(default=18, ge=1, le=24)
    hvac_capacity_kwh_per_hour: float = Field(default=55, ge=0, le=100_000)
    lighting_capacity_kwh_per_hour: float = Field(default=10, ge=0, le=100_000)
    tariff_per_kwh: float = Field(default=8, ge=0, le=100_000)
    carbon_kg_per_kwh: float = Field(default=0.7, ge=0, le=100)

    @model_validator(mode="after")
    def valid_hours(self):
        if self.open_hour >= self.close_hour:
            raise ValueError("close_hour must be later than open_hour")
        return self


class BuildingPublic(BaseModel):
    model_config = ConfigDict(from_attributes=True)
    id: int
    campus_id: int
    code: str
    name: str
    category: str
    floor_area_m2: float
    floor_count: int
    occupancy_capacity: int
    open_hour: int
    close_hour: int
    hvac_capacity_kwh_per_hour: float
    lighting_capacity_kwh_per_hour: float
    tariff_per_kwh: float
    carbon_kg_per_kwh: float


class ScenarioPublic(BaseModel):
    model_config = ConfigDict(from_attributes=True)
    id: int
    building_id: int | None
    created_by: int | None
    name: str
    inputs: dict
    result: dict
    is_approved: bool
    created_at: datetime


class ApprovalUpdate(BaseModel):
    is_approved: bool
