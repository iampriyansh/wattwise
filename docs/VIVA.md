# Viva questions and suggested answers

1. **What is WattWise?** A campus energy decision-support prototype combining a web dashboard, business API and ML service.
2. **Why separate .NET and Python?** .NET owns identity, business rules and relational persistence; Python owns scientific preprocessing, forecasting and simulation.
3. **What does Clean Architecture provide?** Domain rules and application contracts are separated from HTTP and database implementation details.
4. **How is a user authenticated?** ASP.NET Identity verifies the password and the API returns a signed, short-lived JWT; Next stores it in an HttpOnly cookie.
5. **Which roles exist?** Administrator, facility manager and viewer. API authorization enforces permissions server-side.
6. **What does EF Core store?** Identity users/roles, campus building data, scenario inputs/results, and the active thermal model artifact with its checksum.
7. **How does the frontend reach the API?** Through a Next.js server route that attaches the Bearer JWT and forwards requests.
8. **What is the thermal twin?** A single-zone, hourly approximation trained on indoor/outdoor temperatures, occupancy and HVAC energy.
9. **Which algorithms are used?** Ridge regression estimates thermal response and baseload; histogram gradient boosting forecasts energy.
10. **Why keep ASHRAE separate?** Meter/weather data can forecast electricity but does not contain the HVAC/indoor-temperature signals required for thermal calibration.
11. **How are scores evaluated?** A chronological training/validation/test split, with MAE, RMSE and R² on a final holdout and an energy mean baseline.
12. **How does optimization work?** It evaluates candidate setpoints and operating windows, ranks comfort violations before energy, and includes occupancy-based lighting.
13. **Are savings real?** No. Savings are model estimates until validated against authorized real measurements; the provided example data is synthetic.
14. **How is the system tested?** GitHub Actions is configured for all service builds, .NET/ML tests, PostgreSQL migration startup, Compose images, and Playwright UI flow. No current pass is claimed until that workflow succeeds.
15. **What remains after deployment preparation?** Pass CI, configure a durable PostgreSQL plan and backups, deploy services, then verify that the thermal artifact restores after an ML restart and capture current evidence.
