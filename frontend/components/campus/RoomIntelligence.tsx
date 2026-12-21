"use client";

import { type FormEvent, useState } from "react";
import Link from "next/link";
import { Bolt, Check, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { type Alert, type Recommendation, dateAt, number, projected, proxy, send, time, unit } from "@/lib/campus";
import { Badge, Busy, Download, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { useCampusRooms } from "./Timetable";
import { useWorkspace } from "./Workspace";

export function RoomIntelligence({ mode }: { mode: "hvac" | "recommendations" | "anomalies" }) {
  const workspace = useWorkspace();
  const rooms = useCampusRooms();
  const { campus, manager, version, refresh, notify } = workspace;
  const zone = campus?.timeZone ?? "UTC";
  const [selection, setSelection] = useState("");
  const [selectedDate, setDate] = useState("");
  const [source, setSource] = useState("");
  const [severity, setSeverity] = useState("");
  const [busy, setBusy] = useState(false);
  const [opened, setOpened] = useState("");
  const [status, setStatus] = useState("");
  const date = selectedDate || dateAt(zone);
  const roomId = rooms.some(item => item.id === selection) ? selection : rooms[0]?.id ?? "";
  const readingSource = source || (campus?.synthetic ? "synthetic" : "measured");
  const recommendations = useQuery<Recommendation[]>(mode !== "anomalies" && roomId ? `intelligence/recommendations?roomId=${roomId}` : null, version);
  const alerts = useQuery<Alert[]>(mode === "anomalies" && roomId ? `intelligence/anomalies?roomId=${roomId}${severity ? `&severity=${severity}` : ""}` : null, version);
  const rows = (recommendations.data ?? []).filter(item => !status || item.status === status);
  const current = rows.find(item => item.id === opened) ?? rows[0];
  if (!roomId) return <Panel title="Room selection"><Feedback empty="Register a campus room to use room intelligence."/></Panel>;
  async function optimize(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setBusy(true);
    const inputs = new FormData(event.currentTarget);
    try {
      const result = await send<Recommendation>("intelligence/recommendations", "POST",
        { roomId, date, initialC: inputs.get("initialC") ? Number(inputs.get("initialC")) : null });
      setOpened(result.id); setStatus(""); refresh(); notify("Simulated recommendation saved.");
    } catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  async function review(id: string, status: string) {
    setBusy(true);
    try { await send(`intelligence/recommendations/${id}`, "PATCH", { status }); refresh(); notify(`Recommendation ${status}.`); }
    catch (error) { notify((error as Error).message, true); }
    finally { setBusy(false); }
  }
  async function detect() {
    setBusy(true);
    try {
      const result = await send<{ newAlerts: number; screenedHours: number }>(`intelligence/anomalies/${roomId}?source=${readingSource}`, "POST");
      refresh(); notify(`Screened ${result.screenedHours} hours and found ${result.newAlerts} new alerts.`);
    } catch (error) { notify((error as Error).message, true); }
    finally { setBusy(false); }
  }
  return <>
    <div className="ww-filters">
      <Field label="Room"><select className={field} value={roomId} onChange={event => { setSelection(event.target.value); setOpened(""); }}>
        {rooms.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}
      </select></Field>
      {mode === "hvac" && <Field label="Scenario date"><input className={field} type="date" value={date} onChange={event => setDate(event.target.value)}/></Field>}
      {mode === "recommendations" && <Field label="Review status"><select className={field} value={status} onChange={event => setStatus(event.target.value)}>
        <option value="">All statuses</option><option value="pending">Pending review</option><option value="approved">Approved</option><option value="rejected">Rejected</option>
      </select></Field>}
      {mode === "anomalies" && <>
        <Field label="Reading source"><select className={field} value={readingSource} onChange={event => setSource(event.target.value)}>
          {["measured", "estimated", "simulated", "synthetic"].map(item => <option value={item} key={item}>{item}</option>)}
        </select></Field>
        <Field label="Severity"><select className={field} value={severity} onChange={event => setSeverity(event.target.value)}>
          <option value="">All severities</option><option value="warning">Warning</option><option value="high">High</option>
        </select></Field>
      </>}
    </div>
    {mode === "hvac" && manager && <Panel title="Generate a room schedule" description="Baseline and optimized profiles share occupancy, weather, equipment, and initial temperature.">
      <form className="ww-panel-body flex flex-wrap items-end gap-3" onSubmit={optimize}>
        <Field label="Initial indoor temperature (optional °C)"><input className={field} name="initialC" type="number" min={-40} max={85} step="0.1" placeholder="Recent sensor reading or comfort midpoint"/></Field>
        <Busy busy={busy}><Bolt size={15}/> Generate schedule</Busy>
      </form>
    </Panel>}
    {mode === "anomalies" ? <Panel title="Detected energy anomalies" description="Isolation Forest screens historical load. Operating and thermal rules flag specific conditions."
      action={manager && <Button size="sm" onClick={detect} disabled={busy}>{busy ? "Screening…" : "Screen recent readings"}</Button>}>
      <Feedback error={alerts.error} loading={alerts.loading}><Table rows={(alerts.data ?? []).filter(item => item.source === readingSource)} rowKey={item => item.id}
        search={item => `${item.kind} ${item.severity} ${item.evidence}`} columns={[
          { title: "Event", render: item => item.kind }, { title: "Severity", render: item => <Badge tone={item.severity === "high" ? "red" : "amber"}>{item.severity}</Badge> },
          { title: "Local time", render: item => new Date(item.hour).toLocaleString("en-GB", { timeZone: zone }) },
          { title: "Source", render: item => item.source }, { title: "Evidence", render: item => item.evidence }, { title: "Recommended action", render: item => item.action }
        ]}/></Feedback>
    </Panel> : <>
      <Panel title="Room recommendations" action={mode === "recommendations" && <Link className="ww-link" href="/dashboard/hvac">Generate schedule</Link>}>
        <Feedback loading={recommendations.loading} error={recommendations.error}>
          <Table rows={rows} rowKey={row => row.id} columns={[
            { title: "Scenario date", render: row => <button type="button" className="ww-link" onClick={() => setOpened(row.id)}>{row.date}</button> },
            { title: "Review status", render: row => <Badge tone={row.status === "approved" ? "green" : row.status === "rejected" ? "red" : "amber"}>{row.status}</Badge> },
            { title: "Baseline", render: row => unit(row.baselineKwh, "kWh") }, { title: "Optimized", render: row => unit(row.optimizedKwh, "kWh") },
            { title: "Occupied comfort", render: row => row.occupiedHours ? `${row.comfortableHours} / ${row.occupiedHours} h` : "No occupied hours" },
            { title: "Review", render: row => <div className="flex gap-2"><Button variant="outline" size="sm" onClick={() => setOpened(row.id)}>View schedule</Button>
              {manager && row.status === "pending" && <><Button size="sm" disabled={busy} onClick={() => review(row.id, "approved")}><Check size={14}/>Approve</Button>
                <Button variant="ghost" size="sm" disabled={busy} onClick={() => review(row.id, "rejected")}><X size={14}/>Reject</Button></>}</div> }
          ]}/>
        </Feedback>
      </Panel>
      {current && <ScheduleDetail recommendation={current} zone={zone}/>}
    </>}
  </>;
}

function ScheduleDetail({ recommendation, zone }: { recommendation: Recommendation; zone: string }) {
  const result = projected(recommendation);
  return <Panel title={`Hourly schedule · ${recommendation.date}`} description={`Simulated · ${result.model} · Weather: ${recommendation.weatherSource}`}
    action={<div className="flex gap-2"><Download href={`${proxy}reports/recommendations/${recommendation.id}/csv`}>CSV</Download>
      <Download href={`${proxy}reports/recommendations/${recommendation.id}/pdf`}>PDF</Download></div>}>
    {result.warning && <Feedback error={result.warning}/>}
    <Table rows={result.optimized.hours} rowKey={row => row.hour} columns={[
      { title: "Local hour", render: row => time(row.hour, zone) }, { title: "People", render: row => `${row.occupants} · ${row.occupancySource}` },
      { title: "HVAC setpoint", render: row => row.setpointC === null ? "Off recommended" : unit(row.setpointC, "°C") },
      { title: "Lighting", render: row => row.lightingRecommended ? "On recommended" : "Off recommended" },
      { title: "Indoor", render: row => unit(row.indoorC, "°C") }, { title: "Baseline kWh", render: row => number(result.baseline.hours.find(hour => hour.hour === row.hour)?.energyKwh ?? 0) },
      { title: "Optimized kWh", render: row => number(row.energyKwh) }
    ]}/>
  </Panel>;
}
