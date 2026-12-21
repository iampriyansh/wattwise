"""Administrator-only user administration."""
from fastapi import APIRouter, Depends, HTTPException, Query
from sqlalchemy import func, select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from ..database import get_session
from ..models import User
from ..security import find_user, hash_password, require_roles
from .schemas import RoleUpdate, UserCreate, UserPublic

router = APIRouter(prefix="/api/users", tags=["user management"])


@router.get("", response_model=list[UserPublic])
def list_users(
    limit: int = Query(50, ge=1, le=100),
    offset: int = Query(0, ge=0),
    _admin: User | None = Depends(require_roles("administrator")),
    session: Session = Depends(get_session),
):
    return list(session.scalars(select(User).order_by(User.id).limit(limit).offset(offset)))


@router.post("", response_model=UserPublic, status_code=201)
def create_user(
    payload: UserCreate,
    _admin: User | None = Depends(require_roles("administrator")),
    session: Session = Depends(get_session),
):
    email = payload.email.strip().lower()
    if find_user(session, email):
        raise HTTPException(status_code=409, detail="An account with this email already exists.")
    display_name = payload.display_name.strip()
    if not display_name:
        raise HTTPException(status_code=422, detail="Display name cannot be blank.")
    user = User(email=email, display_name=display_name, password_hash=hash_password(payload.password), role=payload.role)
    session.add(user)
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise HTTPException(status_code=409, detail="An account with this email already exists.")
    session.refresh(user)
    return user


@router.patch("/{user_id}/role", response_model=UserPublic)
def update_role(
    user_id: int,
    payload: RoleUpdate,
    _admin: User | None = Depends(require_roles("administrator")),
    session: Session = Depends(get_session),
):
    user = session.get(User, user_id)
    if user is None:
        raise HTTPException(status_code=404, detail="User not found.")
    if user.role == "administrator" and payload.role != "administrator":
        admins = session.scalar(
            select(func.count()).select_from(User).where(
                User.role == "administrator", User.is_active.is_(True)
            )
        )
        if user.is_active and admins <= 1:
            raise HTTPException(status_code=409, detail="Promote another active administrator before changing the last administrator's role.")
    user.role = payload.role
    session.commit()
    session.refresh(user)
    return user
