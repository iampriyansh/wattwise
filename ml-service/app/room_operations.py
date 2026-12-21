"""Room-scale thermal projections and energy anomaly screening."""
import math
from typing import Literal

import numpy as np
from fastapi import APIRouter
from pydantic import BaseModel, Field, model_validator
from sklearn.ensemble import IsolationForest
from sklearn.metrics import precision_recall_fscore_support

router = APIRouter()


class RoomInput(BaseModel):
    hour: str
    local_hour: int = Field(ge=0, le=23)
    outdoor_c: float = Field(ge=-70, le=70)
    humidity: float = Field(ge=0, le=100)
    occupants: int = Field(ge=0)
    occupancy_source: str


class RoomScenario(BaseModel):
    hours: list[RoomInput] = Field(min_length=1, max_length=26)
    area_m2: float = Field(gt=0)
    min_comfort_c: float
    max_comfort_c: float
    initial_c: float = Field(ge=-40, le=85)
    open_hour: int
    close_hour: int
    hvac_kw: float = Field(ge=0)
    lighting_kw: float = Field(ge=0)
    computer_kw: float = Field(ge=0)
    other_kw: float = Field(ge=0)

    @model_validator(mode="after")
    def valid_limits(self):
        if self.min_comfort_c >= self.max_comfort_c or not 0 <= self.open_hour < self.close_hour <= 24:
            raise ValueError("Invalid comfort or operating limits")
        return self


def run_profile(scenario, target, lead, baseline=False):
    indoor = scenario.initial_c
    output = []
    envelope = scenario.area_m2 * 0.006
    inertia = scenario.area_m2 * 0.065
    hours = scenario.hours
    for index, row in enumerate(hours):
        occupied = row.occupants > 0
        operating = scenario.open_hour <= row.local_hour < scenario.close_hour
        preparing = any(next_hour.occupants > 0 for next_hour in hours[index + 1:index + 1 + lead])
        cooling = operating if baseline else occupied or preparing
        lighting = scenario.lighting_kw if (operating if baseline else occupied) else 0
        equipment = scenario.other_kw * (0.65 if occupied else 0.05) + scenario.computer_kw * (0.8 if occupied else 0.03)
        ac = 0.0
        worst_low, worst_high = indoor, indoor
        for _ in range(4):
            gains = envelope * (row.outdoor_c - indoor) + row.occupants * 0.1 + lighting + equipment
            cop = max(1.5, 3.1 - max(0, row.outdoor_c - 28) * 0.04 - max(0, row.humidity - 65) * 0.007)
            desired_kw = (gains + (indoor - target) * inertia * 4) / cop
            power = min(scenario.hvac_kw, max(0, desired_kw)) if cooling else 0
            ac += power / 4
            indoor += (gains - power * cop) / (inertia * 4)
            worst_low = min(worst_low, indoor)
            worst_high = max(worst_high, indoor)
        deviation = max(0, scenario.min_comfort_c - worst_low, worst_high - scenario.max_comfort_c) if occupied else 0
        output.append({
            "hour": row.hour, "occupants": row.occupants, "occupancySource": row.occupancy_source,
            "indoorC": round(indoor, 3), "hvacKwh": round(ac, 5), "lightingKwh": round(lighting, 5),
            "equipmentKwh": round(equipment, 5), "energyKwh": round(ac + lighting + equipment, 5),
            "setpointC": target if cooling and scenario.hvac_kw > 0 else None,
            "lightingRecommended": lighting > 0, "comfortViolationC": round(deviation, 4),
        })
    return {
        "hours": output,
        "energyKwh": sum(hour["energyKwh"] for hour in output),
        "comfortableHours": sum(hour["occupants"] > 0 and hour["comfortViolationC"] <= 0.001 for hour in output),
        "occupiedHours": sum(hour["occupants"] > 0 for hour in output),
        "comfortDeviation": sum(hour["comfortViolationC"] for hour in output),
    }


@router.post("/v1/rooms/optimize")
def optimize(scenario: RoomScenario):
    midpoint = (scenario.min_comfort_c + scenario.max_comfort_c) / 2
    baseline = run_profile(scenario, midpoint, 0, baseline=True)
    candidates = [
        run_profile(scenario, setpoint, lead)
        for setpoint in (scenario.min_comfort_c, midpoint, scenario.max_comfort_c - min(0.25, (scenario.max_comfort_c - scenario.min_comfort_c) / 2))
        for lead in (0, 1, 2)
    ]
    best = min([baseline, *candidates], key=lambda profile: (
        -profile["comfortableHours"], round(profile["comfortDeviation"], 3), profile["energyKwh"]
    ))
    return {
        "source": "simulated", "model": "Room resistance-capacitance projection with inventory loads",
        "baseline": baseline, "optimized": best,
        "warning": "Occupied comfort limits are infeasible for part of this scenario." if best["comfortableHours"] != best["occupiedHours"] else None,
    }


class AnomalySample(BaseModel):
    hour: str
    local_hour: int = Field(ge=0, le=23)
    source: Literal["measured", "estimated", "simulated", "synthetic"]
    occupants: int = Field(ge=0)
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
        if row.occupants == 0 and row.hvac >= 0.15:
            add("unoccupied cooling", "warning", f"{row.hvac:.2f} kWh HVAC with zero reported occupants.", "Check the room schedule, occupancy source and AC timer.")
        if row.occupants == 0 and not operating and total >= 0.5:
            add("after-hours load", "warning", f"{total:.2f} kWh recorded outside operating hours.", "Check standby loads and equipment shutdown routines.")
        if row.indoor_c is not None and row.occupants and not request.min_comfort_c <= row.indoor_c <= request.max_comfort_c:
            add("comfort violation", "high", f"{row.indoor_c:.1f} C during occupied hours.", "Review cooling capacity, equipment condition and setpoints.")
        if index in outliers:
            comparable = [sample for sample in reference if sample.local_hour == row.local_hour and bool(sample.occupants) == bool(row.occupants)]
            if not comparable:
                continue
            equipment_limit = float(np.quantile([sample.equipment for sample in comparable], 0.95))
            total_limit = float(np.quantile([sample.hvac + sample.lighting + sample.equipment for sample in comparable], 0.95))
            if row.equipment > equipment_limit * 1.25 + 0.05:
                add("equipment anomaly", "warning", f"{row.equipment:.2f} kWh equipment load; reference upper bound {equipment_limit:.2f} kWh.", "Inspect high-load equipment or changes in room use.")
            elif total > total_limit * 1.15 + 0.05:
                add("high energy use", "warning", f"{total:.2f} kWh; reference upper bound {total_limit:.2f} kWh.", "Compare the meter profile with similar room hours.")
    return {"alerts": alerts, "referenceHours": len(reference), "screenedHours": len(recent)}


@router.get("/v1/rooms/anomaly-evaluation")
def evaluate_anomalies():
    rng = np.random.default_rng(42)
    train = rng.normal([1.5, 0.4, 0.8], [0.2, 0.06, 0.1], (600, 3))
    normal = rng.normal([1.5, 0.4, 0.8], [0.2, 0.06, 0.1], (180, 3))
    events = normal[:30].copy()
    for index, event in enumerate(events):
        event[index % 3] += [2.0, 0.7, 1.5][index % 3]
    forest = IsolationForest(n_estimators=70, contamination=0.03, random_state=42).fit(train)
    predicted = forest.predict(np.vstack([normal, events])) == -1
    labels = np.asarray([False] * len(normal) + [True] * len(events))
    precision, recall, f1, _ = precision_recall_fscore_support(labels, predicted, average="binary", zero_division=0)
    return {"dataSource": "synthetic injected load spikes", "trainingHours": len(train), "evaluationHours": len(labels),
            "injectedEvents": len(events), "precision": precision, "recall": recall, "f1": f1}
