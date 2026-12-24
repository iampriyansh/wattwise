# WattWise

WattWise is a campus energy decision-support application. The Next.js workspace manages campuses, rooms, timetables, meter readings, and operating recommendations through the ASP.NET Core API. PostgreSQL stores campus operations data and model evaluations. The Python FastAPI service runs thermal simulation, HVAC optimization, anomaly screening, and ASHRAE forecasting.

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

Docker Compose discovers `docker-compose.yml` by default. The Vite and Python monolith source and `compose.legacy.yaml` are historical references for the migration.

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
docker compose up --build
```

Open `http://localhost:3000` and sign in with the configured bootstrap administrator. PostgreSQL migrations run when the API starts. Select **Load demo campus** on the empty dashboard or in **Settings** to create a synthetic campus with three buildings, nine floors, 27 rooms, equipment, weekly timetables, and 90 complete days of hourly readings. The demo loader can be run again without duplicating the campus. Stop with Ctrl+C, then `docker compose -f docker-compose.yml down`. The named volumes retain PostgreSQL and model data.

## Service responsibilities

- **Next.js frontend** — protected campus dashboard, inventory and timetable workspaces, energy analytics, schematic 2D and 3D twin, recommendation review, reports, and model tools. The session JWT lives in an HttpOnly SameSite cookie with Secure enabled by default in production.
- **ASP.NET Core API** — Identity and JWT, role checks (`administrator`, `facility_manager`, `viewer`), campus and scenario data, weather caching, reporting, notifications, EF Core migrations, validation, JSON logs, health checks, and ML-service calls.
- **Python ML service** — service-key-protected API for thermal CSV training, energy forecast and optimization simulation, plus ASHRAE meter/weather forecast evaluation. Compose uses its private network; the current free Render web-service preview calls it over HTTPS with the shared API key. Its local model file is a cache; the .NET API persists the active thermal artifact in PostgreSQL and restores it when needed.
- **PostgreSQL** — Identity, campus hierarchy, timetables, hourly occupancy and energy, weather, optimization and alerts, notification receipts, scenarios, and model artifacts and evaluation metrics.

Key environment values are shown in `docker-compose.yml`, `.env.example`, `render.yaml`, and `deployment/README.md`. `ML_SERVICE_API_KEY` must match on API and ML service. Keep secrets out of source control and browser-visible `NEXT_PUBLIC_*` variables.

## Campus operations

- Set the campus time zone and coordinates in **Settings**. Enable the Open-Meteo forecast for that campus to populate the weather cache. Weather hours carry their forecast or synthetic-fallback provenance. [Open-Meteo forecast documentation](https://open-meteo.com/en/docs)
- Create locations and equipment before adding timetables. The timetable CSV template uses room UUIDs, weekday values 0–6 starting on Sunday, minutes after midnight, and ISO dates for holidays and special events. Imports are atomic. The occupancy view keeps scheduled estimates, measured counts, and manager overrides visible independently.
- Enter room meter readings or generate rated-load estimates in **Energy Analytics**. Historical charts, exports, and dashboard totals use the selected reading source. Cost and carbon estimates use building tariffs and electricity emission factors. Daily demand forecasts use matching local weekdays and hours from the preceding 28 days and require coverage for all selected rooms to produce a campus daily total.
- **HVAC Optimization** compares a baseline with a room resistance-capacitance simulation using the same inventory, occupancy, weather, and initial temperature. The optimizer uses peak planned occupancy within an hour when a measured count or override is unavailable. Review comfort warnings, approve or reject the recommendation, and export its hour-by-hour operating schedule.
- Screen a room and reading source in **Anomaly Detection**. WattWise uses operating rules and an Isolation Forest trained on earlier samples when sufficient history exists. **Model Performance** exports thermal and ASHRAE holdout metrics and evaluation of the anomaly algorithm on synthetic load spikes.

## Data and model limits

The campus demo and bundled thermal training sample are synthetic. Use the templates under **Dataset Management** with validated thermal readings or a user-obtained ASHRAE meter and weather subset. Model metrics describe their evaluation dataset. The original scenario simulator represents one building zone. The room twin uses individual room geometry and equipment ratings with a simplified model, and its layout is schematic. Optimization creates operating recommendations and review records. Physical controls require a separately authorized integration.

The .NET API persists the active thermal artifact and checksum in PostgreSQL. Before each simulation, it checks the ML service model version and restores the artifact from PostgreSQL if that service restarted. ASHRAE evaluation is stateless and does not persist an estimator. Render's free database remains temporary; review provider limits before relying on hosted persistence.

## Checks

GitHub Actions installs dependencies in cloud runners and runs a Next.js production build, .NET tests, PostgreSQL migration and API checks, Python ML tests, container builds, and a Playwright campus workflow. The workflow covers role restrictions, timetable conflicts, occupancy overrides, scenarios, HVAC exports, anomalies, and notification acknowledgement.

- Frontend: run `npm ci` and `npm run build` in `frontend/` with Node.js 22.
- API: run `dotnet test backend/WattWise.Tests/WattWise.Tests.csproj` and `dotnet build backend/WattWise.API/WattWise.API.csproj` from the repository root.
- ML service: install `ml-service/requirements.txt` and `httpx` in a Python 3.12 environment, then run `python -m unittest discover -s tests -p test_ml_service.py`.
- Browser smoke test: start the Compose stack, export the same `BOOTSTRAP_ADMIN_EMAIL` and `BOOTSTRAP_ADMIN_PASSWORD` used for Compose, install `playwright`, and run `python -m playwright install chromium` and `python -m unittest discover -s tests -p next_e2e.py`. The test creates a uniquely named demo building and scenario and saves a screenshot in `docs/current-screenshots/`. Set `PLAYWRIGHT_CHANNEL` to `chrome` or `msedge` to use an installed browser.

## Documentation

See the project structure, system design and deployment guide. [Project structure](docs/PROJECT_STRUCTURE.md) · [System design](docs/SYSTEM_DESIGN.md) · [Deployment guide](deployment/README.md)
