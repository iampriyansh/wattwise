# Architecture requirement traceability

The official Xebia Project 15 rubric was not included, so this matrix maps only to the user's current architecture request.

| Requirement | Implemented source | Verification state |
| --- | --- | --- |
| Next.js App Router, TypeScript, responsive dashboard | `frontend/app`, `frontend/components` | CI build and full-stack browser flow configured; not run here |
| Tailwind, shadcn-style UI, Recharts, Three.js | `frontend/tailwind.config.ts`, `components/ui`, `Analytics.tsx`, `BuildingTwin.tsx` | Dependency/build validation pending CI |
| Protected pages and secure auth | Next login routes/middleware, `AuthController`, JWT cookie proxy | End-to-end login/role path configured; pending CI |
| ASP.NET Core 10 Clean Architecture | `backend/WattWise.*` projects | .NET build/unit CI configured; pending CI |
| Identity, JWT, RBAC and PostgreSQL | `WattWise.Infrastructure/WattWiseDbContext.cs`, API auth/users/buildings/scenarios controllers | PostgreSQL startup migration and health CI configured; pending CI |
| FluentValidation, DI, global errors, logs, Swagger | `WattWise.Application/Simulation.cs`, `FluentValidationActionFilter.cs`, API `Program.cs` | Build pending CI; Swagger enabled in development |
| Python ML service and model artifacts | `ml-service/app` and independent Dockerfile | API tests and Docker build configured; pending CI |
| ML forecasting/evaluation and thermal/HVAC/lighting simulation | `ml-service/app/engine.py`, `app/main.py` | Synthetic model smoke configured; no real-data metrics claimed |
| .NET-to-Python HttpClient integration | `WattWise.Infrastructure/PythonMlClient.cs`, `WattWise.API/Controllers/MlController.cs` | Full-stack simulation E2E configured; pending CI |
| Reporting and scenario persistence | `ScenariosController`, `ReportsController`, EF migration | PostgreSQL migration/health and browser flow configured; pending CI |
| Separate Dockerfiles and Compose | `frontend/Dockerfile`, `backend/WattWise.API/Dockerfile`, `ml-service/Dockerfile`, `docker-compose.yml` | Compose/image build jobs configured; pending CI |
| Vercel, Render, GitHub Actions | `frontend/vercel.json`, `render.yaml`, `.github/workflows/ci.yml` | Configuration only; no deployment or workflow run claimed |

The former Vite/Python monolith remains as migration reference until the replacement build passes. Run CI and address all failures before deleting the legacy files or submitting generated documents.
