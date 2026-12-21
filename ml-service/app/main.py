"""Private ML, thermal simulation, and optimization service."""
import os
import base64
import hashlib
import io
import binascii
import secrets
from pathlib import Path
from threading import RLock
from typing import Annotated
from uuid import uuid4

from fastapi import Depends, FastAPI, File, Header, HTTPException, UploadFile
from pydantic import BaseModel, Field, model_validator

from .engine import Twin, ashrae, csv_rows, demo
from .room_operations import router as room_router
from .room_thermal import router as thermal_router

app = FastAPI(title="WattWise ML Service", version="1.0.0", docs_url=None, redoc_url=None)
service_key = os.environ.get("ML_SERVICE_API_KEY", "")
if not service_key or len(service_key) < 32:
    raise RuntimeError("ML_SERVICE_API_KEY must be set to at least 32 characters.")
model_dir = Path(os.environ.get("ML_MODEL_DIR", "/tmp/wattwise-model"))
model_dir.mkdir(parents=True, exist_ok=True)
artifact_path = model_dir / "thermal-twin.joblib"
lock = RLock()
try:
    import joblib
    twin = joblib.load(artifact_path) if artifact_path.exists() else Twin(demo(), "Synthetic demonstration (90 days)")
    current_sha256 = hashlib.sha256(artifact_path.read_bytes()).hexdigest() if artifact_path.exists() else "synthetic-demo"
except Exception:
    twin = Twin(demo(), "Synthetic demonstration (90 days)")
    current_sha256 = "synthetic-demo"


class SimulationRequest(BaseModel):
    building_id: str
    scenario_name: str = Field(min_length=1, max_length=160)
    outdoor_peak_c: float = Field(ge=15, le=50)
    initial_indoor_c: float = Field(ge=15, le=40)
    occupants: int = Field(ge=0, le=100_000)
    target_c: float = Field(ge=18, le=32)
    min_comfort_c: float = Field(ge=18, le=30)
    max_comfort_c: float = Field(ge=19, le=32)
    open_hour: int = Field(default=8, ge=0, le=23)
    close_hour: int = Field(default=18, ge=1, le=24)
    capacity_kwh: float = Field(default=55, ge=0, le=100_000)
    tariff_per_kwh: float = Field(default=8, ge=0, le=100_000)
    carbon_kg_per_kwh: float = Field(default=0.7, ge=0, le=100)

    @model_validator(mode="after")
    def valid_comfort(self):
        if self.min_comfort_c >= self.max_comfort_c:
            raise ValueError("min_comfort_c must be below max_comfort_c")
        if self.open_hour >= self.close_hour:
            raise ValueError("open_hour must be earlier than close_hour")
        return self


class RestoreRequest(BaseModel):
    artifact_base64: str = Field(min_length=1, max_length=35_000_000)
    sha256: str = Field(pattern=r"^[a-f0-9]{64}$")


def authorize(x_ml_service_key: Annotated[str | None, Header()] = None):
    if x_ml_service_key is None or not secrets.compare_digest(x_ml_service_key, service_key):
        raise HTTPException(status_code=401, detail="Invalid service credential")


app.include_router(room_router, dependencies=[Depends(authorize)])
app.include_router(thermal_router, dependencies=[Depends(authorize)])


@app.get("/health")
def health():
    return {"status": "ok", "model_source": twin.source}


@app.post("/v1/simulate", dependencies=[Depends(authorize)])
def simulate(request: SimulationRequest):
    scenario = type("Scenario", (), {
        "peak": request.outdoor_peak_c,
        "initial": request.initial_indoor_c,
        "occupants": request.occupants,
        "open_hour": request.open_hour,
        "close_hour": request.close_hour,
        "hvac_start": 6,
        "hvac_end": 21,
        "target": request.target_c,
        "min_comfort": request.min_comfort_c,
        "max_comfort": request.max_comfort_c,
        "capacity": request.capacity_kwh,
        "tariff": request.tariff_per_kwh,
        "carbon_factor": request.carbon_kg_per_kwh,
    })()
    try:
        with lock:
            result = twin.simulation(scenario)
    except (ValueError, FloatingPointError) as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc
    return {"scenario_id": str(uuid4()), "result": result}


@app.post("/v1/models/train", dependencies=[Depends(authorize)])
async def train(file: UploadFile = File(...)):
    global twin, current_sha256
    if file.size is not None and file.size > 15_000_000:
        raise HTTPException(status_code=413, detail="Training file exceeds 15 MB")
    raw = await file.read(15_000_001)
    if len(raw) > 15_000_000:
        raise HTTPException(status_code=413, detail="Training file exceeds 15 MB")
    try:
        rows = csv_rows(raw)
        candidate = Twin(rows, "User-supplied thermal CSV")
    except (ValueError, UnicodeError) as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc
    with lock:
        import joblib
        buffer = io.BytesIO()
        joblib.dump(candidate, buffer)
        artifact = buffer.getvalue()
        current_sha256 = hashlib.sha256(artifact).hexdigest()
        temp_path = artifact_path.with_suffix(f".{current_sha256}.tmp")
        temp_path.write_bytes(artifact)
        os.replace(temp_path, artifact_path)
        twin = candidate
    return {"metrics": candidate.metrics, "artifact_base64": base64.b64encode(artifact).decode("ascii"), "sha256": current_sha256}


@app.get("/v1/models/current", dependencies=[Depends(authorize)])
def current_model():
    with lock:
        return {"sha256": current_sha256}


@app.post("/v1/models/restore", dependencies=[Depends(authorize)])
def restore_model(request: RestoreRequest):
    global twin, current_sha256
    try:
        artifact = base64.b64decode(request.artifact_base64, validate=True)
    except (ValueError, binascii.Error) as exc:
        raise HTTPException(status_code=422, detail="Model artifact is not valid base64.") from exc
    actual_sha256 = hashlib.sha256(artifact).hexdigest()
    if actual_sha256 != request.sha256:
        raise HTTPException(status_code=422, detail="Model artifact checksum does not match.")
    try:
        import joblib
        candidate = joblib.load(io.BytesIO(artifact))
        if not isinstance(candidate, Twin):
            raise ValueError("Artifact is not a WattWise thermal model.")
    except Exception as exc:
        raise HTTPException(status_code=422, detail="Model artifact cannot be loaded by this service version.") from exc
    with lock:
        temp_path = artifact_path.with_suffix(f".{actual_sha256}.tmp")
        temp_path.write_bytes(artifact)
        os.replace(temp_path, artifact_path)
        twin = candidate
        current_sha256 = actual_sha256
    return {"status": "restored", "sha256": actual_sha256}


@app.post("/v1/ashrae/forecast", dependencies=[Depends(authorize)])
async def forecast_ashrae(
    train_file: UploadFile = File(...), weather_file: UploadFile = File(...),
    metadata_file: UploadFile | None = File(default=None), building_id: int = 0, site_id: int | None = None,
):
    train_bytes = await train_file.read(40_000_001)
    weather_bytes = await weather_file.read(40_000_001)
    metadata_bytes = await metadata_file.read(15_000_001) if metadata_file else None
    if max(len(train_bytes), len(weather_bytes)) > 40_000_000 or (metadata_bytes and len(metadata_bytes) > 15_000_000):
        raise HTTPException(status_code=413, detail="ASHRAE upload exceeds the 40 MB per-meter/weather or 15 MB metadata limit")
    try:
        return ashrae(train_bytes, weather_bytes, building_id, site_id, metadata_bytes)
    except (ValueError, KeyError, UnicodeError) as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc
