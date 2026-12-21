"""Saved scenario history, comparison, and recommendation approval."""
from fastapi import APIRouter, Depends, HTTPException, Query
from sqlalchemy import select
from sqlalchemy.orm import Session

from ..database import get_session
from ..models import SimulationScenario, User
from ..security import get_current_user, require_roles
from .schemas import ApprovalUpdate, ScenarioPublic

router = APIRouter(prefix="/api/scenarios", tags=["scenario reports"])


def visible_query(user: User | None):
    query = select(SimulationScenario).order_by(SimulationScenario.created_at.desc())
    if user is not None and user.role != "administrator":
        query = query.where(SimulationScenario.created_by == user.id)
    return query


@router.get("", response_model=list[ScenarioPublic])
def list_scenarios(
    limit: int = Query(50, ge=1, le=100),
    offset: int = Query(0, ge=0),
    user: User | None = Depends(get_current_user),
    session: Session = Depends(get_session),
):
    return list(session.scalars(visible_query(user).limit(limit).offset(offset)))


@router.get("/compare", response_model=list[ScenarioPublic])
def compare_scenarios(
    scenario_ids: list[int] = Query(min_length=2, max_length=5),
    user: User | None = Depends(get_current_user),
    session: Session = Depends(get_session),
):
    if len(set(scenario_ids)) != len(scenario_ids):
        raise HTTPException(status_code=422, detail="Scenario IDs must be unique.")
    records = list(session.scalars(visible_query(user).where(SimulationScenario.id.in_(scenario_ids))))
    if len(records) != len(scenario_ids):
        raise HTTPException(status_code=404, detail="One or more scenarios were not found.")
    return records


@router.patch("/{scenario_id}/approval", response_model=ScenarioPublic)
def approve_scenario(
    scenario_id: int,
    payload: ApprovalUpdate,
    user: User | None = Depends(require_roles("administrator", "facility_manager")),
    session: Session = Depends(get_session),
):
    scenario = session.get(SimulationScenario, scenario_id)
    if scenario is None:
        raise HTTPException(status_code=404, detail="Scenario not found.")
    if user is not None and user.role != "administrator" and scenario.created_by != user.id:
        raise HTTPException(status_code=403, detail="You can approve only your own scenarios.")
    scenario.is_approved = payload.is_approved
    session.commit()
    session.refresh(scenario)
    return scenario
