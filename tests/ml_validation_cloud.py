import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "ml-service"))
from app.engine import Twin, demo

metrics = Twin(demo(), "Synthetic demonstration (90 days)").metrics
Path("ml-validation.json").write_text(json.dumps(metrics, indent=2), encoding="utf-8")
print(Path("ml-validation.json").read_text(encoding="utf-8"))
