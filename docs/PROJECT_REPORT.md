# WattWise — Campus Building Energy Optimizer with Digital Twin

## Abstract

WattWise is a campus facility decision-support system with three independently deployable services. A Next.js TypeScript dashboard handles authenticated user workflows and visualization. An ASP.NET Core 10 API owns Identity, JWT roles, business rules, PostgreSQL persistence, reporting and orchestration. A Python FastAPI service performs hourly energy forecasting, thermal simulation, comfort-aware HVAC scheduling, occupancy-linked lighting, model training and ASHRAE meter/weather evaluation. The system is designed to compare baseline and optimized operating scenarios while exposing the assumptions and measured-data limitations of its outputs.

## Problem statement

Campus facility teams need a way to organize building metadata, review energy information and compare proposed HVAC schedules against a comfort band. Meter history alone does not explain indoor temperature response; a thermal model requires measured indoor/outdoor temperature and HVAC/occupancy observations. The system therefore separates optional ASHRAE electricity forecasting from a thermal model trained on a different data schema.

## Objectives

- Organize campus building records and user roles in a relational PostgreSQL database.
- Authenticate through ASP.NET Core Identity and signed JWTs, with administrator/facility-manager/viewer authorization.
- Train and evaluate energy/thermal models using chronological train, validation and holdout partitions.
- Simulate a 24-hour thermal response and search candidate HVAC setpoints/windows and occupancy-based lighting.
- Persist simulation inputs/results, show estimates, and export user-scoped scenario history.
- Package the web application, business API and ML service independently for cloud builds.

## Architecture and technology

The browser uses Next.js App Router, TypeScript, Tailwind CSS, accessible shadcn-style source components, Recharts and React Three Fiber/Three.js. An HttpOnly SameSite cookie protects the JWT; a Next.js server route attaches the Bearer token when forwarding requests. ASP.NET Core 10 uses Clean Architecture projects, EF Core, Npgsql, Identity, JWT bearer authentication, FluentValidation, exception handling, JSON logging and Swagger in development. Python FastAPI exposes a service-key-protected ML API. PostgreSQL stores users, buildings, scenarios, and the active thermal artifact/checksum. The API restores that artifact after an ML service restart.

## ML and optimization methodology

The Python service retains the project thermal engine. Thermal response and base load use regularized Ridge regression; energy forecasting uses histogram gradient boosting. Hyperparameters are selected using chronological validation data. ASHRAE meter forecasts align electricity with weather and optionally verify a building-to-site mapping from metadata. Evaluation reports MAE, RMSE and R² against an untouched final holdout and a mean baseline. The search enumerates half-degree setpoints and HVAC start/end windows, ranks occupied comfort violations before energy, and compares occupancy-linked lighting against the existing operating scenario.

The thermal twin is a single-zone approximation. Hourly occupancy and outdoor weather inputs are scenario values. ASHRAE meter rows do not reveal indoor temperature or separate HVAC and lighting energy, so ASHRAE predictions do not calibrate the thermal coefficients. No model score, campus saving or operational control claim is made without a current dataset run and independent review.

## Data model and API

EF Core migrations define ASP.NET Identity tables, buildings and simulation scenarios. The API exposes `/api/auth/register` (disabled by default), `/api/auth/login`, `/api/buildings`, `/api/scenarios`, `/api/users`, `/api/reports/scenarios.csv`, `/api/ml/train-thermal`, `/api/ml/forecast-ashrae`, and `/health`. Manager/admin roles can add buildings and simulate. Only administrators manage roles and train models. Non-administrators see their own saved scenario history. The API forwards validated ML work to `/v1/simulate`, `/v1/models/train`, and `/v1/ashrae/forecast` using a service credential.

## Reliability and deployment

`docker-compose.yml` builds separate Next.js, ASP.NET and Python images and starts PostgreSQL. The .NET API applies EF migrations during startup and exposes database readiness. GitHub Actions is configured to build/test frontend, .NET and ML, start PostgreSQL for migration/API health, validate Compose configuration, and build each image. Render and Vercel configuration is preparation only; no cloud deployment has been executed. Multi-replica deployments should run migrations as a controlled one-off job rather than concurrently at app startup.

## Verification status and known limitations

This architecture change has not been built or tested locally. The cloud workflow has not run in this workspace. Do not copy historical archive logs as current verification. The previous frontend and Python API files remain as migration reference until the new CI build passes. ASHRAE evaluation returns scores without persisting a reusable ASHRAE estimator. The thermal model uses building hours, tariff and HVAC capacity, but does not use all building metadata such as lighting capacity. Real ASHRAE files, real campus measurements, actual screenshots, generated final DOCX/PDF/PPTX and deployment URLs are not included.

## Conclusion

The target service boundaries and deployment scaffolding are now represented in source. The next submission gate is a successful GitHub Actions run, followed by fixing all build/migration issues, capturing fresh UI screenshots, and generating final documents from actual CI evidence. Until those steps pass, this is an architecture migration in progress rather than a verified final application.
