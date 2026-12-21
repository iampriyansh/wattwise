"""Report deterministic synthetic-demo holdout metrics for CI, never campus data."""
import json
import math
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from backend.engine import Twin, demo


def main():
    twin = Twin(demo(), "Synthetic demonstration (90 days)")
    metrics = twin.metrics
    required = (
        "thermal_mae", "thermal_rmse", "thermal_r2",
        "energy_mae", "energy_rmse", "energy_r2",
        "energy_baseline_mae", "energy_baseline_rmse", "energy_baseline_r2",
    )
    assert metrics["train_rows"] + metrics["validation_rows"] + metrics["test_rows"] == metrics["rows"]
    assert metrics["fit_rows"] == metrics["train_rows"] + metrics["validation_rows"]
    assert set(metrics["energy_feature_importance"]) == {"hour_sin", "hour_cos", "outdoor_temperature_c", "occupants"}
    assert all(key in metrics and math.isfinite(metrics[key]) for key in required)
    assert metrics["energy_mae"] < metrics["energy_baseline_mae"], "synthetic forecast must beat the documented mean baseline"
    print(json.dumps({"dataset": "synthetic demo only", "rows": metrics["rows"], "train_rows": metrics["train_rows"], "test_rows": metrics["test_rows"], "metrics": {key: metrics[key] for key in required}}, indent=2))


if __name__ == "__main__":
    main()
