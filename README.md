# WattWise

WattWise is a campus building energy decision-support application. Its primary backend is ASP.NET Core Web API on .NET 10. A separate Python FastAPI service handles thermal simulation, energy forecasting, HVAC schedule/setpoint search, occupancy-driven lighting, and ASHRAE evaluation. A Next.js App Router frontend talks only to the .NET API through an HttpOnly-cookie server proxy.

## Repository layout

```text
WattWise/
├── frontend/                       # Next.js, TypeScript, Tailwind, Recharts, Three.js
├── backend/
│   ├── WattWise.API/               # ASP.NET Core controllers, JWT, HTTP pipeline
│   ├── WattWise.Application/       # Contracts and FluentValidation rules
│   ├── WattWise.Domain/            # Campus/building/scenario entities
│   ├── WattWise.Infrastructure/    # EF Core, Identity, PostgreSQL, Python client
│   └── WattWise.Tests/             # .NET unit tests
├── ml-service/                     # Python FastAPI and thermal/energy ML engine
├── datasets/                       # Dataset instructions; no private/competition data
├── docs/                           # Project and architecture documentation
├── deployment/                     # Vercel/Render operational guidance
├── .github/workflows/ci.yml        # Frontend, .NET, ML, PostgreSQL and image checks
└── docker-compose.yml              # Three services and local PostgreSQL
```

The previous Vite UI and Python FastAPI monolith are still present as migration reference: `frontend/src/`, `backend/main.py`, `backend/api/`, and the old root `Dockerfile`/`compose.yaml`. They are not part of the new .NET/Next deployment path. Use `frontend/app/`, `backend/WattWise.*`, `ml-service/`, the individual service Dockerfiles, and root `docker-compose.yml` for the new architecture. The legacy source cleanup is pending a verified replacement build.

## Run the stack with Docker Compose

Install Docker Desktop separately if it is not available. From PowerShell, create an untracked `.env` file with unique values, then start the stack:

```dotenv
POSTGRES_PASSWORD=replace-with-a-unique-local-password
ML_SERVICE_API_KEY=replace-with-at-least-32-random-characters
JWT_SECRET_KEY=replace-with-at-least-32-random-characters
BOOTSTRAP_ADMIN_EMAIL=admin@example.edu
BOOTSTRAP_ADMIN_PASSWORD=replace-with-a-long-unique-password
```

```powershell
docker compose -f docker-compose.yml up --build
```

Open `http://localhost:3000`. PostgreSQL migrations run when the API starts. The default demo user is the configured bootstrap administrator; there is no hard-coded password. Stop with Ctrl+C, then `docker compose -f docker-compose.yml down`. To retain PostgreSQL and model artifact data, keep volumes; `down -v` deletes them.

## Service responsibilities

- **Next.js frontend** — protected dashboard, login UI, building and simulation workflows, model upload controls, charts and conceptual 3D massing. The JWT is stored in a Secure/HttpOnly/SameSite cookie, never browser local storage.
- **ASP.NET Core API** — ASP.NET Core Identity, JWT and role checks (`administrator`, `facility_manager`, `viewer`), building/scenario data, reporting, EF Core migrations, validation, structured JSON logs, health checks, Swagger in development, and ML-service calls.
- **Python ML service** — service-key-protected API for thermal CSV training, energy forecast and optimization simulation, plus ASHRAE meter/weather forecast evaluation. Compose uses its private network; the current free Render web-service preview calls it over HTTPS with the shared API key. Its local model file is a cache; the .NET API persists the active thermal artifact in PostgreSQL and restores it when needed.
- **PostgreSQL** — Identity, buildings, scenarios, and the active thermal model artifact/checksum. EF Core migration runs at API startup.

Key environment values are shown in `docker-compose.yml`, `.env.example`, `render.yaml`, and `deployment/README.md`. `ML_SERVICE_API_KEY` must match on API and ML service. Keep secrets out of source control and browser-visible `NEXT_PUBLIC_*` variables.

## Data and model limits

The bundled thermal demo is synthetic. No ASHRAE competition files or verified campus measurements are bundled. Upload a validated thermal CSV or user-obtained ASHRAE `train.csv`, `weather_train.csv`, and optional `building_metadata.csv`; retain dataset attribution. Model metrics describe only the uploaded dataset's chronological holdout. Forecast savings are simulation estimates, not measured energy savings. The model is single-zone and does not issue commands to physical HVAC equipment.

The .NET API persists the active thermal artifact and checksum in PostgreSQL. Before each simulation, it checks the ML service model version and restores the artifact from PostgreSQL if that service restarted. ASHRAE evaluation is stateless and does not persist an estimator. Render's free database remains temporary; review provider limits before relying on hosted persistence.

## Checks

GitHub Actions installs dependencies in cloud runners and runs a Next.js production build, .NET tests/build, PostgreSQL migration/API health integration, ML-service API checks, Compose config validation, and independent Docker image builds. These jobs run only after the repository is pushed to GitHub; this workspace has not run those checks. No deployment or live URL is claimed.

To run manually after provisioning toolchains: `npm install && npm run build` in `frontend/`; `dotnet test backend/WattWise.Tests/WattWise.Tests.csproj` and `dotnet build backend/WattWise.API/WattWise.API.csproj`; install `ml-service/requirements.txt` in a dedicated Python environment and run `python -m unittest discover -s tests -p test_ml_service.py`. No local dependency installs or tests were run for this architecture change.

## Documentation

See [docs/PROJECT_STRUCTURE.md](docs/PROJECT_STRUCTURE.md), [docs/SYSTEM_DESIGN.md](docs/SYSTEM_DESIGN.md), and [deployment/README.md](deployment/README.md). Older submission materials under `docs/` may still describe the previous monolith and must be refreshed after a successful CI run and current screenshots are available.
