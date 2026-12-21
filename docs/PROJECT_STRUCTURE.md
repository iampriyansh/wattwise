# WattWise repository structure

```text
WattWise/
├── frontend/
│   ├── app/                         # Next.js App Router, pages and auth/API routes
│   ├── components/                  # Dashboard, charts, Three.js and UI primitives
│   ├── lib/                         # Frontend utilities
│   ├── Dockerfile                   # Standalone Next.js runtime image
│   └── vercel.json                  # Next.js Vercel project settings
├── backend/
│   ├── WattWise.API/                # ASP.NET Core 10 API, auth, reports, health
│   ├── WattWise.Application/        # DTO contracts, service interfaces, validators
│   ├── WattWise.Domain/             # Building and simulation scenario entities
│   ├── WattWise.Infrastructure/     # EF Core, Identity, migration, ML HttpClient
│   ├── WattWise.Tests/              # Unit tests for request validation
│   └── Directory.Build.props        # Shared .NET 10 and compiler settings
├── ml-service/
│   ├── app/main.py                  # Private FastAPI service and ML endpoints
│   ├── app/engine.py                # Thermal model, energy forecast and optimizer
│   ├── Dockerfile                   # Independent Python service image
│   └── requirements.txt             # ML runtime dependencies
├── datasets/                        # Dataset provenance/format instructions only
├── docs/                            # College report and diagrams (refresh after CI)
├── deployment/README.md             # Local Compose and Vercel/Render setup
├── tests/test_ml_service.py         # Python service API smoke/unit tests
├── docker-compose.yml               # PostgreSQL + .NET API + ML + Next.js
├── render.yaml                      # Render multi-service blueprint
└── .github/workflows/ci.yml         # Builds and tests all three application services
```

## Migration reference files

The former Vite app remains under `frontend/src/` with its old Vite config and package lock. The former Python monolith remains under `backend/main.py`, `backend/api/`, `backend/engine.py`, and `backend/storage.py`. Root `Dockerfile`, `compose.yaml`, `alembic.ini`, and `migrations/` also belong to that earlier stack. New deployment files do not use these legacy paths. Keep them until the new stack builds and the cloud migration job succeeds; then remove or archive them in a separate cleanup.
