# Testing and deployment verification

## Current status

The local checks cover the .NET API and PostgreSQL schema, Python room optimization and anomaly screening, the Next.js production build, and the campus workflow in Playwright. The browser workflow checks login, scenario approval, CSV and PDF exports, timetable conflicts, occupancy overrides, room recommendations, notifications and viewer access. The screenshots and generated DOCX, PDF and PPTX are available under `docs/exports/` after the local run.

Historical logs in `docs/archive/` predate this architecture and must not be cited as verification for current source.

## Cloud commands used by CI

- Run `npm ci` and `npm run build` in `frontend/` using the committed lockfile.
- `dotnet test backend/WattWise.Tests/WattWise.Tests.csproj -c Release`
- `dotnet build backend/WattWise.API/WattWise.API.csproj -c Release`
- `python -m unittest discover -s tests -p test_ml_service.py -v`
- `docker compose -f docker-compose.yml config --quiet`
- Docker builds for `frontend/`, `backend/WattWise.API/Dockerfile`, and `ml-service/`
- Compose-backed browser flow with a temporary PostgreSQL database, then screenshot capture

The .NET API runs `Database.MigrateAsync()` at startup. CI's PostgreSQL health request checks that the configured migration and schema can connect. Multi-replica production should use a dedicated, serialized migration step.

## Deployment preparation

- **Vercel:** import `frontend/`; set server-side `WATTWISE_API_URL` to the ASP.NET API origin. Never publish JWT or ML credentials as `NEXT_PUBLIC_*` variables.
- **Render:** `render.yaml` describes an API service, Python service and managed PostgreSQL. The API calls the ML endpoint using a shared service key. The preview configuration uses HTTPS for that call.
- **Local Compose:** root `docker-compose.yml` builds the three services and PostgreSQL. `.env.example` documents secret names; replace every placeholder before starting.
- Configure bootstrap administrator credentials, JWT signing secret, ML service key, exact CORS origins and database credentials in host-managed secret settings.
- Verify login, role denials, building creation, scenario save, CSV export, migration health and DB persistence after deployment before recording URLs.

The .NET API stores the active thermal artifact and checksum in PostgreSQL and restores it into the ML service when its in-memory model version differs. Hosted persistence depends on durable PostgreSQL storage and successful API-to-ML connectivity.

## Database recovery

Use `pg_dump -Fc` from the matching PostgreSQL version to create a backup. Restore it into a separate database with `pg_restore --exit-on-error` and check the migration history, campus inventory, scenarios and model artifacts before switching an application to the restored database. Store backups alongside other access-controlled database data.
