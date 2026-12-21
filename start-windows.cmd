@echo off
setlocal
cd /d "%~dp0"
where docker >nul 2>nul || (echo Docker Desktop is required. Install/start it separately, then retry.& exit /b 1)
if not exist ".env" (
  echo Copy .env.example to .env, replace all sample values, and retry.
  exit /b 1
)
docker compose -f docker-compose.yml up --build
