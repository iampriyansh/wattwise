"""Campus and building configuration endpoints."""
from fastapi import APIRouter, Depends, HTTPException, Query
from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from ..database import get_session
from ..models import Building, Campus, User
from ..security import get_current_user, require_roles
from .schemas import BuildingCreate, BuildingPublic, CampusCreate, CampusPublic

router = APIRouter(tags=["campuses and buildings"])


@router.get("/api/campuses", response_model=list[CampusPublic])
def list_campuses(_user: User | None = Depends(get_current_user), session: Session = Depends(get_session)):
    return list(session.scalars(select(Campus).order_by(Campus.name)))


@router.post("/api/campuses", response_model=CampusPublic, status_code=201)
def create_campus(
    payload: CampusCreate,
    _admin: User | None = Depends(require_roles("administrator")),
    session: Session = Depends(get_session),
):
    campus = Campus(name=payload.name.strip(), timezone=payload.timezone)
    session.add(campus)
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise HTTPException(status_code=409, detail="Campus name already exists.")
    session.refresh(campus)
    return campus


@router.get("/api/buildings", response_model=list[BuildingPublic])
def list_buildings(
    campus_id: int | None = Query(default=None, gt=0),
    limit: int = Query(default=50, ge=1, le=100),
    offset: int = Query(default=0, ge=0),
    _user: User | None = Depends(get_current_user),
    session: Session = Depends(get_session),
):
    query = select(Building).order_by(Building.name).limit(limit).offset(offset)
    if campus_id is not None:
        query = query.where(Building.campus_id == campus_id)
    return list(session.scalars(query))


@router.get("/api/buildings/{building_id}", response_model=BuildingPublic)
def get_building(building_id: int, _user: User | None = Depends(get_current_user), session: Session = Depends(get_session)):
    building = session.get(Building, building_id)
    if building is None:
        raise HTTPException(status_code=404, detail="Building not found.")
    return building


@router.post("/api/buildings", response_model=BuildingPublic, status_code=201)
def create_building(
    payload: BuildingCreate,
    _admin: User | None = Depends(require_roles("administrator")),
    session: Session = Depends(get_session),
):
    if session.get(Campus, payload.campus_id) is None:
        raise HTTPException(status_code=404, detail="Campus not found.")
    building = Building(**payload.model_dump())
    session.add(building)
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise HTTPException(status_code=409, detail="Building code already exists for this campus.")
    session.refresh(building)
    return building
