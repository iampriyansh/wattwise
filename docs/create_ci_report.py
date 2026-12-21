"""Create an evidence index only from a successful downstream GitHub Actions job."""
from datetime import datetime, timezone
import json
import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent
EXPORTS = ROOT / "exports"
RESULTS = ROOT / "ci-results" / "ml-validation.json"
DOCS = [
    "WattWise_Project_Report.docx",
    "WattWise_Project_Report.pdf",
    "WattWise_Project_Presentation.pptx",
]


def main():
    run_id = os.environ.get("GITHUB_RUN_ID")
    commit = os.environ.get("GITHUB_SHA")
    repository = os.environ.get("GITHUB_REPOSITORY")
    if not (run_id and commit and repository):
        raise SystemExit("This evidence report must run inside GitHub Actions.")
    if not RESULTS.is_file():
        raise SystemExit("The CI ML validation artifact is missing.")
    missing = [name for name in DOCS if not (EXPORTS / name).is_file()]
    if missing:
        raise SystemExit("Generated document(s) missing: " + ", ".join(missing))
    ml = json.loads(RESULTS.read_text(encoding="utf-8"))
    screenshot_root = ROOT / "current-screenshots"
    screenshots = sorted(p.name for p in screenshot_root.rglob("*.png")) if screenshot_root.exists() else []
    report = [
        "# GitHub Actions verification report",
        "",
        f"- **UTC time:** {datetime.now(timezone.utc).isoformat(timespec='seconds')}",
        f"- **Commit:** `{commit}`",
        f"- **Workflow run:** [{run_id}](https://github.com/{repository}/actions/runs/{run_id})",
        "- **Scope:** Next.js build, .NET unit/API build, PostgreSQL EF migration and health, Python ML service/holdout, Compose validation, three Docker builds, Playwright login/building/simulation, and DOCX/PDF/PPTX generation completed because this downstream artifact job ran.",
        "- **ML data:** synthetic demonstration only; not campus measurements.",
        "",
        "## Synthetic demo holdout metrics",
        "",
        f"- Rows: {ml['rows']} total; {ml['train_rows']} training; {ml['test_rows']} holdout.",
        "- Values in `synthetic-ml-validation.json` come from the CI-run model. They must not be represented as real campus accuracy.",
        "",
        "## Browser screenshots",
        "",
    ]
    report.extend([f"- `{name}`" for name in screenshots] or ["- No screenshot files were found."])
    report += ["", "## Generated documents", ""]
    report.extend(f"- `{name}`" for name in DOCS)
    (EXPORTS / "CI_VERIFICATION.md").write_text("\n".join(report) + "\n", encoding="utf-8")
    (EXPORTS / "synthetic-ml-validation.json").write_text(RESULTS.read_text(encoding="utf-8"), encoding="utf-8")


if __name__ == "__main__":
    main()
