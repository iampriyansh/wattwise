"""Hourly energy anomaly screening and evaluation."""
import math
from typing import Literal

import numpy as np
from fastapi import APIRouter
from pydantic import BaseModel, Field
from sklearn.ensemble import IsolationForest
from sklearn.metrics import precision_recall_fscore_support

router = APIRouter()


class AnomalySample(BaseModel):
    hour: str
    local_hour: int = Field(ge=0, le=23)
    source: Literal["measured", "estimated", "simulated", "synthetic"]
    occupants: int = Field(ge=0)
    occupancy_source: str
    hvac: float = Field(ge=0)
    lighting: float = Field(ge=0)
    equipment: float = Field(ge=0)
    indoor_c: float | None = None


class AnomalyRequest(BaseModel):
    rows: list[AnomalySample] = Field(max_length=2300)
    min_comfort_c: float
    max_comfort_c: float
    open_hour: int
    close_hour: int


def features(row):
    angle = row.local_hour * math.pi / 12
    return [row.hvac, row.lighting, row.equipment, row.occupants, math.sin(angle), math.cos(angle)]


def load_limits(reference):
    lower, upper = np.quantile(reference, [0.25, 0.75], axis=0)
    return np.maximum(np.max(reference, axis=0), upper + 3 * (upper - lower)) + 0.05


@router.post("/v1/rooms/anomalies")
def anomalies(request: AnomalyRequest):
    rows = request.rows
    reference_count = max(0, len(rows) - 168)
    reference = rows[:reference_count]
    recent = rows[reference_count:]
    outliers = set()
    if len(reference) >= 72 and recent:
        detector = IsolationForest(n_estimators=70, contamination=0.03, random_state=42)
        detector.fit([features(row) for row in reference])
        outliers = {index for index, label in enumerate(detector.predict([features(row) for row in recent])) if label == -1}
    alerts = []
    for index, row in enumerate(recent):
        def add(kind, severity, evidence, action):
            alerts.append({"hour": row.hour, "source": row.source, "kind": kind, "severity": severity, "evidence": evidence, "action": action})

        operating = request.open_hour <= row.local_hour < request.close_hour
        total = row.hvac + row.lighting + row.equipment
        if row.occupants == 0 and row.occupancy_source != "unavailable" and row.hvac >= 0.15:
            add("unoccupied cooling", "warning", f"{row.hvac:.2f} kWh HVAC with zero occupants ({row.occupancy_source}).", "Check the room schedule, occupancy source and AC timer.")
        if row.occupants == 0 and not operating and total >= 0.5:
            add("after-hours load", "warning", f"{total:.2f} kWh recorded outside operating hours; occupancy source: {row.occupancy_source}.", "Check standby loads and equipment shutdown routines.")
        if row.indoor_c is not None and row.occupants and not request.min_comfort_c <= row.indoor_c <= request.max_comfort_c:
            add("comfort violation", "high", f"{row.indoor_c:.1f} C during occupied hours ({row.occupancy_source}).", "Review cooling capacity, equipment condition and setpoints.")
        comparable = [sample for sample in reference if sample.local_hour == row.local_hour and bool(sample.occupants) == bool(row.occupants)]
        if len(comparable) < 4:
            continue
        loads = np.array([[sample.hvac, sample.lighting, sample.equipment] for sample in comparable])
        spikes = np.array([row.hvac, row.lighting, row.equipment]) > load_limits(loads)
        if index not in outliers and not spikes.any():
            continue
        equipment_limit = float(np.quantile(loads[:, 2], 0.95))
        total_limit = float(np.quantile(loads.sum(axis=1), 0.95))
        if spikes[2] or row.equipment > equipment_limit * 1.25 + 0.05:
            add("equipment anomaly", "warning", f"{row.equipment:.2f} kWh equipment load; reference upper bound {equipment_limit:.2f} kWh.", "Inspect high-load equipment or changes in room use.")
        elif spikes.any() or total > total_limit * 1.15 + 0.05:
            add("high energy use", "warning", f"{total:.2f} kWh total; HVAC, lighting and equipment recorded {row.hvac:.2f}, {row.lighting:.2f} and {row.equipment:.2f} kWh.", "Compare the meter profile with similar room hours.")
    return {"alerts": alerts, "referenceHours": len(reference), "screenedHours": len(recent)}


@router.get("/v1/rooms/anomaly-evaluation")
def evaluate_anomalies():
    rng = np.random.default_rng(42)
    train = rng.normal([1.5, 0.4, 0.8], [0.2, 0.06, 0.1], (600, 3))
    normal = rng.normal([1.5, 0.4, 0.8], [0.2, 0.06, 0.1], (180, 3))
    events = rng.normal([1.5, 0.4, 0.8], [0.2, 0.06, 0.1], (30, 3))
    for index, event in enumerate(events):
        event[index % 3] += [2.0, 0.7, 1.5][index % 3]
    forest = IsolationForest(n_estimators=70, contamination=0.03, random_state=42).fit(train)
    evaluation = np.vstack([normal, events])
    predicted = (forest.predict(evaluation) == -1) | (evaluation > load_limits(train)).any(axis=1)
    labels = np.asarray([False] * len(normal) + [True] * len(events))
    precision, recall, f1, _ = precision_recall_fscore_support(labels, predicted, average="binary", zero_division=0)
    return {"dataSource": "synthetic injected load spikes", "trainingHours": len(train), "evaluationHours": len(labels),
            "injectedEvents": len(events), "precision": precision, "recall": recall, "f1": f1}
