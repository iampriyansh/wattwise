# Testing and deployment verification

## Current status

The new architecture has not been built or tested in this workspace. `.github/workflows/ci.yml` runs frontend build, .NET tests/build, PostgreSQL-backed EF migration/API health, Python ML API checks and synthetic metrics, Compose config validation, all three Docker builds, and a full-stack Playwright login/building/simulation screenshot. A downstream job generates DOCX, PDF and PPTX after these jobs pass. No current test result, screenshot, deployment URL or real-data score is claimed.

Historical logs in `docs/archive/` predate this architecture and must not be cited as verification for current source.

## Cloud commands used by CI

- Regenerate `frontend/package-lock.json` from the Next.js manifest, then run `npm ci && npm run build` in the cloud runner. The lockfile is uploaded as a workflow artifact for repository adoption.
- `dotnet test backend/WattWise.Tests/WattWise.Tests.csproj -c Release`
- `dotnet build backend/WattWise.API/WattWise.API.csproj -c Release`
- `python -m unittest discover -s tests -p test_ml_service.py -v`
- `docker compose -f docker-compose.yml config --quiet`
- Docker builds for `frontend/`, `backend/WattWise.API/Dockerfile`, and `ml-service/`
- Compose-backed browser flow with a temporary PostgreSQL database, then screenshot capture

The .NET API runs `Database.MigrateAsync()` at startup. CI's PostgreSQL health request checks that the configured migration and schema can connect. Multi-replica production should use a dedicated, serialized migration step.

## Deployment preparation

- **Vercel:** import `frontend/`; set server-side `WATTWISE_API_URL` to the ASP.NET API origin. Never publish JWT or ML credentials as `NEXT_PUBLIC_*` variables.
- **Render:** `render.yaml` describes a frontend-independent API service, Python service and managed PostgreSQL. The API references the ML service over Render's internal host/port and shares a service API key.
- **Local Compose:** root `docker-compose.yml` builds the three services and PostgreSQL. `.env.example` documents secret names; replace every placeholder before starting.
- Configure bootstrap administrator credentials, JWT signing secret, ML service key, exact CORS origins and database credentials in host-managed secret settings.
- Verify login, role denials, building creation, scenario save, CSV export, migration health and DB persistence after deployment before recording URLs.

The .NET API stores the active thermal artifact and checksum in PostgreSQL and restores it into the ML service when its in-memory model version differs. Hosted persistence therefore depends on a durable PostgreSQL plan and successful API-to-ML connectivity; the ML container disk is only a cache. Review provider plan limits and cost before provisioning. No paid service was provisioned by this work.
