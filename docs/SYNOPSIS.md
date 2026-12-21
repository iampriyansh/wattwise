# WattWise — Synopsis and abstract

**Project reference:** Xebia / MUIT Project 15, as identified in the existing repository. The official marking rubric was not provided.
**Category:** Campus energy decision support using forecasting, simulation and constrained optimization.

## Problem

Campus facilities staff need to manage building energy while respecting occupied comfort. A meter forecast cannot itself describe indoor temperature response; thermal calibration requires indoor/outdoor temperature, occupancy and HVAC readings. WattWise keeps these use cases distinct and makes scenario assumptions visible.

## Aim and objectives

Build a secure campus building application to organize assets, forecast energy, model hourly indoor conditions, compare HVAC/lighting schedules, and save/share scenario evidence.

1. Store users, roles, campus building metadata and scenarios in PostgreSQL through EF Core.
2. Protect application pages with Identity, JWT and role-based authorization.
3. Use Python to validate inputs, train Ridge/gradient-boosting models, report MAE/RMSE/R², and optimize a 24-hour scenario.
4. Forecast ASHRAE electricity meter data separately from thermal calibration.
5. Provide responsive Next.js charts, conceptual Three.js building visualization and CSV reporting.
6. Build three independently deployable containers and automate tests in GitHub Actions.

## Abstract

WattWise is a full-stack campus building energy decision-support prototype. The Next.js App Router frontend uses TypeScript, Tailwind CSS, Recharts and Three.js. Its ASP.NET Core 10 backend uses Clean Architecture, Identity/JWT, FluentValidation, EF Core, PostgreSQL and role-scoped scenario reporting. A separate Python FastAPI service handles thermal CSV model training, chronological energy evaluation, an hourly digital twin, HVAC/lighting optimization and ASHRAE meter/weather forecasting. The application reports model metrics for the selected holdout and makes no measured-savings claim. Included sample thermal readings are synthetic, ASHRAE competition files are not bundled, and the simulated model does not control real HVAC equipment. Current cloud validation and deployment evidence must be taken from a successful CI run and a real deployment, respectively.
