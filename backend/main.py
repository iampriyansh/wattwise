from pathlib import Path
from threading import RLock
import logging
import numpy as np
from fastapi import FastAPI, HTTPException, Request
from fastapi.middleware.cors import CORSMiddleware
from starlette.middleware.trustedhost import TrustedHostMiddleware
from fastapi.staticfiles import StaticFiles
from fastapi.responses import Response
from fastapi import Depends, Query
from sqlalchemy.orm import Session
import json
from pydantic import BaseModel, Field, model_validator
from . import config, database
from .engine import Twin, demo, csv_rows, ashrae, HEADER
from . import storage
from .models import AppState, Building, OptimizationResult, SimulationScenario, User
from .security import find_user, get_current_user, hash_password, require_roles
from .api import auth as auth_api, buildings as buildings_api, scenarios as scenarios_api, users as users_api
import io,csv,base64

logger=logging.getLogger("wattwise.api")
app=FastAPI(title="WattWise API",version="1.0.0")
if config.CORS_ORIGINS:
    app.add_middleware(CORSMiddleware,allow_origins=list(config.CORS_ORIGINS),allow_methods=["GET","POST","PATCH"],allow_headers=["Content-Type","Authorization"])
if config.ALLOWED_HOSTS:
    app.add_middleware(TrustedHostMiddleware,allowed_hosts=list(config.ALLOWED_HOSTS))

@app.middleware("http")
async def response_security_headers(request:Request,call_next):
    response=await call_next(request)
    response.headers["X-Content-Type-Options"]="nosniff"
    response.headers["X-Frame-Options"]="DENY"
    response.headers["Referrer-Policy"]="strict-origin-when-cross-origin"
    response.headers["Permissions-Policy"]="camera=(), microphone=(), geolocation=()"
    if config.APP_ENV=="production":
        response.headers["Strict-Transport-Security"]="max-age=31536000"
    return response
lock=RLock()
uploads_disabled=config.UPLOADS_DISABLED
storage.init()
if config.BOOTSTRAP_ADMIN_EMAIL and config.BOOTSTRAP_ADMIN_PASSWORD:
    if len(config.BOOTSTRAP_ADMIN_PASSWORD) < 12:
        raise RuntimeError("BOOTSTRAP_ADMIN_PASSWORD must be at least 12 characters.")
    with database.session_scope() as session:
        bootstrap_admin=find_user(session,config.BOOTSTRAP_ADMIN_EMAIL)
        if bootstrap_admin is None:
            session.add(User(email=config.BOOTSTRAP_ADMIN_EMAIL,display_name="WattWise Administrator",password_hash=hash_password(config.BOOTSTRAP_ADMIN_PASSWORD),role="administrator"))
        elif bootstrap_admin.role != "administrator":
            bootstrap_admin.role="administrator"
saved=storage.get("thermal")
twin=Twin(np.array(saved["rows"]),saved["source"]) if saved else Twin(demo(),"Synthetic demonstration (90 days)")

class Scenario(BaseModel):
    scenario_name:str=Field("Daily scenario",min_length=1,max_length=160)
    building_id:int|None=Field(None,ge=1)
    peak:float=Field(35,ge=15,le=50)
    initial:float=Field(25,ge=15,le=40)
    occupants:int=Field(100,ge=0,le=500)
    open_hour:int=Field(8,ge=1,le=22)
    close_hour:int=Field(18,ge=2,le=24)
    hvac_start:int=Field(6,ge=0,le=23)
    hvac_end:int=Field(21,ge=1,le=24)
    target:float=Field(23,ge=18,le=32)
    min_comfort:float=Field(22,ge=18,le=30)
    max_comfort:float=Field(26,ge=19,le=32)
    capacity:float=Field(55,ge=0,le=500)
    tariff:float=Field(8,ge=0,le=100)
    carbon_factor:float=Field(.7,ge=0,le=5)
    @model_validator(mode="after")
    def ranges(self):
        if self.open_hour>=self.close_hour or self.hvac_start>=self.hvac_end or self.min_comfort>=self.max_comfort: raise ValueError("Closing time and maximum comfort must exceed their lower bounds.")
        return self

if storage.get("last_run") is None:
    initial_scenario=Scenario()
    storage.put("last_run",{"scenario":initial_scenario.model_dump(),"result":twin.simulation(initial_scenario)})

@app.get("/api/health")
def health(response:Response):
    try:
        storage.check()
    except Exception:
        logger.exception("Database readiness check failed")
        response.status_code=503
        return {"status":"degraded","database":storage.DB_KIND,"database_ready":False}
    return {"status":"ok","database":storage.DB_KIND,"database_ready":True}
@app.get("/api/config")
def public_config():
    return {"auth_enabled":config.AUTH_ENABLED,"registration_allowed":config.ALLOW_REGISTRATION}
@app.get("/api/model")
def model(_user:User|None=Depends(get_current_user)):
    with lock: return {"metrics":twin.metrics,"recent":twin.recent,"ashrae":storage.get("ashrae")}
@app.post("/api/simulate")
def simulate(c:Scenario,_user:User|None=Depends(require_roles("administrator","facility_manager")),session:Session=Depends(database.get_session)):
    if c.building_id is not None:
        building=session.get(Building,c.building_id)
        if building is None: raise HTTPException(status_code=404,detail="Building not found.")
        if building.occupancy_capacity and c.occupants>building.occupancy_capacity:
            raise HTTPException(status_code=422,detail="Scenario occupancy exceeds the selected building capacity.")
        c=c.model_copy(update={"open_hour":building.open_hour,"close_hour":building.close_hour,"capacity":building.hvac_capacity_kwh_per_hour,"tariff":building.tariff_per_kwh,"carbon_factor":building.carbon_kg_per_kwh})
    with lock:
        result=twin.simulation(c)
        saved=SimulationScenario(building_id=c.building_id,created_by=_user.id if _user else None,name=c.scenario_name,inputs=c.model_dump(),result=result)
        session.add(saved)
        session.flush()
        result["scenario_id"]=saved.id
        saved.result=result
        session.add(OptimizationResult(scenario_id=saved.id,recommended_setpoint_c=result["optimized"]["target"],hvac_start_hour=result["optimized"]["start"],hvac_end_hour=result["optimized"]["end"],lighting_policy="occupancy_based" if result["optimized"]["smart_lighting"] else "existing_schedule",baseline_energy_kwh=result["baseline"]["energy"],optimized_energy_kwh=result["optimized"]["energy"],comfort_violation_hours=result["optimized"]["violation_hours"],details=result["optimized"]))
        state_key=f"last_run_user_{_user.id}" if _user else "last_run"
        last_run=session.get(AppState,state_key)
        payload=json.dumps({"scenario":c.model_dump(),"result":result},allow_nan=False,separators=(",",":"))
        if last_run is None: session.add(AppState(name=state_key,payload=payload))
        else: last_run.payload=payload
        session.commit()
        return result
@app.get("/api/last-run")
def last(_user:User|None=Depends(get_current_user)):
    if config.AUTH_ENABLED and _user is not None:
        return storage.get(f"last_run_user_{_user.id}") or storage.get("last_run")
    return storage.get("last_run")
@app.get("/api/sample.csv")
def sample():
    f=io.StringIO(); w=csv.writer(f); w.writerow(HEADER); w.writerows(demo())
    return Response(f.getvalue(),media_type="text/csv",headers={"Content-Disposition":"attachment; filename=wattwise_sample.csv"})
@app.post("/api/train")
async def train(request:Request,_user:User|None=Depends(require_roles("administrator","facility_manager"))):
    global twin
    if uploads_disabled: raise HTTPException(403,"User data uploads are disabled for this deployment.")
    raw=await request.body()
    if len(raw)>15_000_000: raise HTTPException(413,"CSV limit is 15 MB.")
    try:
        rows=csv_rows(raw)
        new=Twin(rows,"User-supplied thermal CSV")
        with lock:
            storage.put("thermal",{"rows":rows.tolist(),"source":new.source})
            twin=new
        return new.metrics
    except (ValueError,UnicodeError) as e: raise HTTPException(422,str(e))
@app.post("/api/reset")
def reset(_user:User|None=Depends(require_roles("administrator"))):
    global twin
    with lock:
        new=Twin(demo(),"Synthetic demonstration (90 days)")
        storage.put("thermal",{"rows":new.rows.tolist(),"source":new.source})
        twin=new
        return new.metrics
class AshraeInput(BaseModel):
    train_b64:str
    weather_b64:str
    building_id:int=Field(ge=0)
    site_id:int|None=Field(default=None,ge=0)
    metadata_b64:str|None=None
@app.post("/api/ashrae")
def import_ashrae(p:AshraeInput,_user:User|None=Depends(require_roles("administrator"))):
    if uploads_disabled: raise HTTPException(403,"ASHRAE uploads are disabled for this deployment.")
    if len(p.train_b64)+len(p.weather_b64)+len(p.metadata_b64 or "")>100_000_000: raise HTTPException(413,"Use building-filtered CSV files; combined raw limit is approximately 75 MB.")
    try:
        metadata=base64.b64decode(p.metadata_b64,validate=True) if p.metadata_b64 else None
        result=ashrae(base64.b64decode(p.train_b64,validate=True),base64.b64decode(p.weather_b64,validate=True),p.building_id,p.site_id,metadata)
        storage.put("ashrae",result)
        return result
    except (ValueError,KeyError,UnicodeError) as e: raise HTTPException(422,str(e))
app.include_router(auth_api.router)
app.include_router(buildings_api.router)
app.include_router(scenarios_api.router)
app.include_router(users_api.router)
dist=Path(__file__).resolve().parent.parent/"frontend"/"dist"
if dist.exists(): app.mount("/",StaticFiles(directory=dist,html=True),name="frontend")
