"use client";

import dynamic from "next/dynamic";
import { Component, type ReactNode, useEffect, useState } from "react";
import { Box, Layers3 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { type Occupancy, type Reading, type Recommendation, dateAt, number, projected, time, unit } from "@/lib/campus";
import { Badge, Feedback, Field, Panel, field, useQuery } from "./controls";
import { useCampusRooms } from "./Timetable";
import { useWorkspace } from "./Workspace";
import type { Space } from "./TwinScene";

const Scene = dynamic(() => import("./TwinScene"), { ssr: false, loading: () => <Feedback loading/> });
class SceneBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  state = { failed: false };
  static getDerivedStateFromError() { return { failed: true }; }
  render() { return this.state.failed ? <Feedback empty="WebGL could not start. Switch to the 2D view."/> : this.props.children; }
}

export function DigitalTwin() {
  const { campus, campusId, buildings, floors, version } = useWorkspace();
  const rooms = useCampusRooms();
  const campusBuildings = buildings.filter(item => item.campusId === campusId);
  const [buildingSelection, setBuilding] = useState("");
  const [floorSelection, setFloor] = useState("");
  const [roomSelection, setRoom] = useState("");
  const [dateSelection, setDate] = useState("");
  const [hourSelection, setHour] = useState("");
  const [sourceSelection, setSource] = useState("");
  const [metric, setMetric] = useState("temperature");
  const [three, setThree] = useState(false);
  useEffect(() => {
    const building = new URLSearchParams(window.location.search).get("building");
    if (building) setBuilding(building);
  }, []);
  const buildingId = campusBuildings.find(item => item.id === buildingSelection)?.id ?? campusBuildings[0]?.id ?? "";
  const buildingFloors = floors.filter(item => item.buildingId === buildingId);
  const visibleFloors = buildingFloors.filter(item => !floorSelection || item.id === floorSelection);
  const visible = rooms.filter(item => visibleFloors.some(level => level.id === item.floorId));
  const selected = visible.find(item => item.id === roomSelection) ?? visible[0];
  const zone = campus?.timeZone ?? "UTC";
  const source = sourceSelection || (campus?.synthetic ? "synthetic" : "simulated");
  const date = dateSelection || dateAt(zone, campus?.synthetic && source === "synthetic" ? -1 : 0);
  const query = new URLSearchParams({ campusId, buildingId, date, source });
  if (floorSelection) query.set("floorId", floorSelection);
  const readings = useQuery<Reading[]>(buildingId ? `energy/readings?${query}` : null, version);
  const occupancy = useQuery<Record<string, Occupancy[]>>(buildingId ? `timetable/occupancy?buildingId=${buildingId}&date=${date}${floorSelection ? `&floorId=${floorSelection}` : ""}` : null, version);
  const recommendations = useQuery<Recommendation[]>(selected ? `intelligence/recommendations?roomId=${selected.id}` : null, version);
  const roomOccupancy = selected ? occupancy.data?.[selected.id] ?? [] : [];
  const hours = [...new Set([...(readings.data ?? []).map(item => item.hour), ...roomOccupancy.map(item => item.hour)])].sort();
  const hour = hours.includes(hourSelection) ? hourSelection : hours.find(value => time(value, zone).startsWith("12")) ?? hours[0];
  const atHour = new Map((readings.data ?? []).filter(value => value.hour === hour).map(value => [value.roomId, value]));
  const selectedReading = selected ? atHour.get(selected.id) : undefined;
  const observed = roomOccupancy.find(value => value.hour === hour);
  const recommendation = recommendations.data?.find(value => value.date === date);
  const plan = recommendation ? projected(recommendation).optimized.hours.find(value => Date.parse(value.hour) === Date.parse(hour)) : undefined;
  const heat = (id: string, capacity: number) => {
    if (metric === "occupancy") {
      const count = occupancy.data?.[id]?.find(item => item.hour === hour)?.effective;
      return count === undefined ? "#dce5df" : `hsl(175 55% ${86 - 48 * Math.min(1, count / capacity)}%)`;
    }
    const value = atHour.get(id);
    if (!value || (metric === "temperature" && value.indoorC === null)) return "#dce5df";
    const intensity = metric === "temperature" ? Math.max(0, Math.min(1, ((value.indoorC ?? 22) - 20) / 14))
      : Math.max(0, Math.min(1, (value.hvacKwh + value.lightingKwh + value.equipmentKwh) / 8));
    return metric === "temperature" ? `hsl(${165 - intensity * 145} 57% ${72 - intensity * 14}%)` : `hsl(156 45% ${84 - intensity * 52}%)`;
  };
  const spaces: Space[] = visible.map(item => ({ id: item.id, label: item.name,
    level: visibleFloors.find(level => level.id === item.floorId)?.level ?? 0, color: heat(item.id, item.capacity) }));
  if (!campusBuildings.length) return <Panel title="Campus digital twin"><Feedback empty="Add a building and rooms to explore the campus twin."/></Panel>;
  return <>
    <div className="ww-filters">
      <Field label="Building"><select className={field} value={buildingId} onChange={event => { setBuilding(event.target.value); setFloor(""); setRoom(""); }}>
        {campusBuildings.map(item => <option value={item.id} key={item.id}>{item.name}</option>)}
      </select></Field>
      <Field label="Floor"><select className={field} value={floorSelection} onChange={event => { setFloor(event.target.value); setRoom(""); }}>
        <option value="">All floors</option>{buildingFloors.map(item => <option value={item.id} key={item.id}>{item.name}</option>)}
      </select></Field>
      <Field label="Room"><select className={field} value={selected?.id ?? ""} onChange={event => setRoom(event.target.value)}>
        {visible.length ? visible.map(item => <option value={item.id} key={item.id}>{item.number} · {item.name}</option>) : <option value="">No rooms</option>}
      </select></Field>
      <Field label="Date"><input className={field} type="date" value={date} onChange={event => { setDate(event.target.value); setHour(""); }}/></Field>
      <Field label="Local hour"><select className={field} value={hour ?? ""} onChange={event => setHour(event.target.value)}>
        {hours.map(item => <option key={item} value={item}>{time(item, zone)}</option>)}
      </select></Field>
      <Field label="Reading source"><select className={field} value={source} onChange={event => setSource(event.target.value)}>
        {["measured", "estimated", "simulated", "synthetic"].map(item => <option key={item} value={item}>{item}</option>)}
      </select></Field>
    </div>
    <div className="ww-two">
      <Panel title="Building spatial view" description="Schematic layout based on registered floors and rooms" action={<div className="flex gap-2">
        <Button size="sm" variant={!three ? "default" : "outline"} aria-pressed={!three} onClick={() => setThree(false)}><Layers3 size={15}/>2D</Button>
        <Button size="sm" variant={three ? "default" : "outline"} aria-pressed={three} onClick={() => setThree(true)}><Box size={15}/>3D</Button>
      </div>}>
        <div className="ww-panel-body pb-0"><Field label="Overlay"><select className={field} value={metric} onChange={event => setMetric(event.target.value)}>
          <option value="temperature">Room temperature</option><option value="energy">Room energy use</option><option value="occupancy">Room occupancy</option>
        </select></Field></div>
        <Feedback error={readings.error} loading={readings.loading} empty={!spaces.length ? "No rooms on the selected floor." : undefined}>
          {three ? <SceneBoundary><Scene spaces={spaces} selected={selected?.id ?? ""} onSelect={setRoom}/></SceneBoundary> :
            <div className="ww-room-grid">{visibleFloors.map(level => <section key={level.id}><h3>{level.name}</h3><div>{spaces.filter(item => item.level === level.level).map(space => {
              const row = atHour.get(space.id);
              const roomHour = occupancy.data?.[space.id]?.find(value => value.hour === hour);
              return <button type="button" key={space.id} style={{ borderLeftColor: space.color }} aria-pressed={selected?.id === space.id} onClick={() => setRoom(space.id)}>
                <strong>{space.label}</strong><span>{metric === "occupancy" ? roomHour ? `${roomHour.effective} people · ${roomHour.source}` : "No occupancy" :
                  row ? metric === "temperature" ? row.indoorC === null ? "No temperature" : unit(row.indoorC, "°C")
                  : unit(row.hvacKwh + row.lightingKwh + row.equipmentKwh, "kWh") : "No reading"}</span>
              </button>;
            })}</div></section>)}</div>}
        </Feedback>
      </Panel>
      <Panel title={selected?.name ?? "Room detail"} description={`${date}${hour ? ` · ${time(hour, zone)}` : ""} · ${zone}`} action={<Badge tone="green">{source}</Badge>}>
        <div className="ww-panel-body"><dl className="ww-details">
          <dt>Indoor temperature</dt><dd>{selectedReading?.indoorC == null ? "No reading" : unit(selectedReading.indoorC, "°C")}</dd>
          <dt>Occupancy</dt><dd>{observed ? `${observed.effective} people · ${observed.source}` : "No occupancy estimate"}</dd>
          <dt>Scheduled occupancy</dt><dd>{observed?.scheduled ?? "—"}</dd>
          {(["hvacKwh", "lightingKwh", "equipmentKwh"] as const).map((key, index) => <div className="contents" key={key}>
            <dt>{["HVAC", "Lighting", "Equipment"][index]}</dt><dd>{selectedReading ? unit(selectedReading[key], "kWh") : "—"}</dd>
          </div>)}
          <dt>Room comfort limits</dt><dd>{selected ? `${number(selected.minComfortC)}–${number(selected.maxComfortC)} °C` : "—"}</dd>
          <dt>Recommended setpoint</dt><dd>{plan ? plan.setpointC === null ? "Off recommended" : unit(plan.setpointC, "°C") : "No recommendation"}</dd>
          <dt>Recommended lighting</dt><dd>{plan ? plan.lightingRecommended ? "On recommended" : "Off recommended" : "—"}</dd>
        </dl><Feedback error={occupancy.error ?? recommendations.error}/></div>
      </Panel>
    </div>
  </>;
}
