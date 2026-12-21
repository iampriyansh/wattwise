# Final submission checklist

## Application and evidence

- [ ] Push the repository to GitHub and confirm every architecture CI job passes.
- [ ] Review Next.js production build, .NET unit test/API build, PostgreSQL EF migration/health, ML service tests, Compose config and all three Docker image builds.
- [ ] Run full-stack Playwright login, building creation and scenario simulation; keep the fresh CI dashboard screenshot.
- [ ] Replace temporary CI identities with institution-approved non-personal test identities before publicly sharing evidence.
- [ ] Review MAE/RMSE/R² from the current synthetic run and label it synthetic; use no unverified campus saving claim.
- [ ] Obtain authorized real campus data if real calibration/evaluation is required; cite ASHRAE sources and license/terms for user-downloaded data.
- [ ] Verify thermal artifact save/restore using the configured durable PostgreSQL database; the Python container disk is not the source of truth.
- [ ] Only after CI success, deploy Vercel, ASP.NET API, private ML endpoint and managed PostgreSQL; verify login, role restrictions, scenario save, reports, health and persistence.

## Academic documents

- [ ] Add student names, roll numbers, mentor, department, institution and academic year.
- [ ] Download DOCX, PDF and 15-slide PPTX from a successful downstream GitHub Actions artifact; inspect diagrams, page breaks, data labels and screenshots.
- [ ] Add the official Xebia Project 15 rubric and map each requirement to evidence. The repository does not contain the official marking text.
- [ ] Include only current test output and actual uploaded-dataset metrics; retain synthetic/real distinction.
- [ ] Confirm course rules for AI assistance and external dataset disclosure.

## Deployment security

- [ ] Store bootstrap admin password, JWT secret and ML service key in host-managed secrets.
- [ ] Keep production registration disabled and configure exact frontend origin, HTTPS, and same-region internal API-to-ML connectivity.
- [ ] Verify PostgreSQL backup/restore, thermal artifact persistence, and model restore after restarting the ML service.
- [ ] Review current hosting plan costs/limits before provisioning; no paid service should be created without approval.
