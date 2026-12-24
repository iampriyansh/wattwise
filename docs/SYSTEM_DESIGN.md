# System architecture

## Service architecture

```mermaid
flowchart LR
  Browser -->|HTTPS, HttpOnly session cookie| Next[Next.js App Router]
  Next -->|Server-side Bearer JWT proxy| API[ASP.NET Core 10 Web API]
  API -->|EF Core + migrations + thermal artifact| DB[(Managed PostgreSQL)]
  API -->|HttpClient + service key| ML[Python FastAPI ML service]
  ML --> Thermal[Thermal twin + HVAC/lighting optimizer]
  ML --> Forecast[Energy / ASHRAE meter forecasting]
  API --> Reports[Scenario review, operating schedules and CSV/PDF reports]
  API --> Weather[Open-Meteo forecast]
```

Next.js owns the browser session cookie and forwards authenticated API requests server-side. ASP.NET validates the session and loads current Identity roles before applying business rules. The ML service requires a separate service credential. PostgreSQL stores campus inventory, schedules, hourly readings, weather provenance, recommendations, notifications, scenarios and the active thermal artifact. The API restores that artifact from PostgreSQL when the ML service reports a different model version.

## Clean Architecture map

| Layer | Responsibilities |
| --- | --- |
| `WattWise.Domain` | Campus inventory, timetables, readings, notifications, recommendations and scenarios |
| `WattWise.Application` | Request/result contracts, simulation service interfaces, FluentValidation rules |
| `WattWise.Infrastructure` | EF Core context, ASP.NET Identity stores, Npgsql, Python ML HttpClient, migrations |
| `WattWise.API` | Controllers, JWT/role policies, exception handling, structured logs, CORS, health and Swagger |
| `WattWise.Tests` | Validation unit tests; cloud integration job exercises actual PostgreSQL migrations and health |

## Main request flow

1. User submits email/password to the Next.js login route.
2. The .NET Identity endpoint validates credentials and returns a signed, short-lived JWT.
3. Next stores the JWT in an HttpOnly, SameSite cookie; JavaScript cannot read it.
4. The authenticated dashboard calls a same-origin Next server route, which attaches the Bearer token.
5. The API validates role and request constraints, reads or writes PostgreSQL, and calls the ML service over the service network for simulation or training.
6. The API stores simulation request/result JSON and serves a role-scoped scenario list and CSV export.

## Relational ER diagram

```mermaid
erDiagram
  ASPNET_USERS ||--o{ ASPNET_USER_ROLES : assigned
  ASPNET_ROLES ||--o{ ASPNET_USER_ROLES : grants
  CAMPUSES ||--o{ BUILDINGS : contains
  BUILDINGS ||--o{ FLOORS : contains
  FLOORS ||--o{ ROOMS : contains
  ROOMS ||--o{ EQUIPMENT : contains
  ROOMS ||--o{ TIMETABLE_SLOTS : schedules
  ROOMS ||--o{ OCCUPANCY_RECORDS : records
  ROOMS ||--o{ ENERGY_READINGS : records
  ROOMS ||--o{ RECOMMENDATIONS : receives
  CAMPUSES ||--o{ WEATHER_READINGS : caches
  CAMPUSES ||--o{ NOTIFICATIONS : emits
  BUILDINGS ||--o{ SIMULATION_SCENARIOS : has
  ASPNET_USERS ||--o{ SIMULATION_SCENARIOS : creates
  ASPNET_USERS { string Id PK string Email string DisplayName }
  ASPNET_ROLES { string Id PK string Name }
  ASPNET_USER_ROLES { string UserId FK string RoleId FK }
  BUILDINGS { uuid Id PK string Campus string Code string Name float FloorAreaM2 int OccupancyCapacity }
  SIMULATION_SCENARIOS { uuid Id PK uuid BuildingId FK string CreatedByUserId FK string InputsJson string ResultJson bool IsApproved }
```

## UML class diagram

```mermaid
classDiagram
  class Building {
    +Guid Id
    +string Campus
    +string Code
    +string Name
    +double FloorAreaM2
    +int OccupancyCapacity
    +int OpenHour
    +int CloseHour
  }
  class SimulationScenario {
    +Guid Id
    +Guid BuildingId
    +string CreatedByUserId
    +string InputsJson
    +string ResultJson
    +bool IsApproved
  }
  class WattWiseDbContext {
    +DbSet~Building~ Buildings
    +DbSet~SimulationScenario~ Scenarios
  }
  class ISimulationService {
    +RunAsync(request, userId, cancellationToken)
  }
  class PythonMlClient {
    +RunAsync(request, userId, cancellationToken)
    +TrainThermalAsync(data, fileName, cancellationToken)
    +ForecastAshraeAsync(...)
  }
  Building "1" --> "0..*" SimulationScenario : schedules
  WattWiseDbContext --> Building : persists
  WattWiseDbContext --> SimulationScenario : persists
  ISimulationService <|.. PythonMlClient : implements
```

## Request/data flow (DFD level 1)

```mermaid
flowchart TD
  User[Facility user] --> UI[Next.js dashboard]
  UI --> Auth[.NET Identity and JWT]
  UI -->|building/scenario request| API[ASP.NET API]
  API <--> DB[(PostgreSQL)]
  API -->|validated thermal/ASHRAE input| ML[FastAPI ML service]
  ML --> Eval[Forecast scores + comfort/energy simulation]
  Eval --> API
  API --> History[Scenario history/report]
  History --> UI
```

## Security and operations

- Roles are `administrator`, `facility_manager`, and `viewer`. Managers create buildings and simulate. Administrators manage accounts and train models.
- `JWT_SECRET_KEY` and `ML_SERVICE_API_KEY` are required secrets. Public registration defaults off. Configure bootstrap administrator credentials only in service secrets.
- The Next proxy never exposes the JWT to localStorage or React-readable cookies. The API remains the authorization boundary.
- ASP.NET emits JSON structured logs and RFC 7807-style unexpected error details. Health checks return database readiness. Swagger is enabled in development.
- ASP.NET applies EF migrations on startup. For multi-replica production, use a dedicated migration job/lock to avoid concurrent schema migration startup.

## Limits

The thermal model is single-zone. Building hours, tariff and HVAC capacity reach the ML service; other detailed metadata such as lighting capacity does not yet affect the equations. ASHRAE records forecast electricity only and do not identify indoor thermal dynamics. ASHRAE evaluation returns scores but does not persist a reusable estimator. Simulation and savings are estimates, not measured results or equipment controls.
