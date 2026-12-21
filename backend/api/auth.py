"""Registration and JWT session endpoints."""
from fastapi import APIRouter, Depends, HTTPException, status
from fastapi.security import OAuth2PasswordRequestForm
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from .. import config
from ..database import get_session
from ..models import User
from ..security import create_access_token, find_user, get_current_user, hash_password, verify_password
from .schemas import TokenResponse, UserCreate, UserPublic

router = APIRouter(prefix="/api/auth", tags=["authentication"])
DUMMY_PASSWORD_HASH = hash_password("not-a-real-user-password")


@router.post("/register", response_model=UserPublic, status_code=status.HTTP_201_CREATED)
def register(payload: UserCreate, session: Session = Depends(get_session)):
    if not config.ALLOW_REGISTRATION:
        raise HTTPException(status_code=403, detail="Public registration is disabled.")
    email = payload.email.strip().lower()
    if find_user(session, email):
        raise HTTPException(status_code=409, detail="An account with this email already exists.")
    display_name = payload.display_name.strip()
    if not display_name:
        raise HTTPException(status_code=422, detail="Display name cannot be blank.")
    user = User(email=email, display_name=display_name, password_hash=hash_password(payload.password), role="viewer")
    session.add(user)
    try:
        session.commit()
    except IntegrityError:
        session.rollback()
        raise HTTPException(status_code=409, detail="An account with this email already exists.")
    session.refresh(user)
    return user


@router.post("/login", response_model=TokenResponse)
def login(form: OAuth2PasswordRequestForm = Depends(), session: Session = Depends(get_session)):
    email = form.username.strip().lower()
    user = find_user(session, email)
    valid = verify_password(form.password, user.password_hash) if user else verify_password(form.password, DUMMY_PASSWORD_HASH)
    if not user or not valid or not user.is_active:
        raise HTTPException(status_code=401, detail="Invalid email or password.", headers={"WWW-Authenticate": "Bearer"})
    return TokenResponse(access_token=create_access_token(user))


@router.get("/me", response_model=UserPublic)
def me(user: User | None = Depends(get_current_user)):
    if user is None:
        raise HTTPException(status_code=401, detail="Authentication is disabled in local development.")
    return user
