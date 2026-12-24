# WattWise submission pack

These materials describe the current source code and separate synthetic demonstration results from user supplied measurements. The app does not include competition files or verified campus readings. Follow [the final checklist](FINAL_CHECKLIST.md) before submission.

## Materials

- [Project structure](PROJECT_STRUCTURE.md)
- [Project report source](PROJECT_REPORT.md)
- [Synopsis and abstract](SYNOPSIS.md)
- [System design, UML, DFD, and ER diagrams](SYSTEM_DESIGN.md)
- [ML methodology and evaluation interpretation](ML_METHODOLOGY.md)
- [Testing and deployment verification record](TESTING_AND_DEPLOYMENT.md)
- [Viva questions and answers](VIVA.md)
- [Final submission checklist](FINAL_CHECKLIST.md)
- [Requirement traceability](REQUIREMENTS_TRACEABILITY.md)
- [Presentation source, 15-slide outline](PRESENTATION.md)
- [Historical test/build/browser logs](archive/)

To generate the DOCX, PDF and 15-slide PPTX locally, install `docs/requirements-docs.txt` and run `python docs/generate_submission.py` from the repository root. The generator writes to `docs/exports/` and includes the dashboard screenshot when available from the Playwright smoke test. GitHub Actions also packages the documents, screenshot and synthetic holdout metrics as a workflow artifact. Add institution and team details before submitting.

The existing image at [screenshots/dashboard-historical.png](screenshots/dashboard-historical.png) is a historical captured artifact and is not evidence for the current edited source.
