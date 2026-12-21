"use client";

import { type FormEvent, useState } from "react";
import { type Occupancy, type Reading, dateAt, number, send, time } from "@/lib/campus";
import { Badge, Busy, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { useCampusRooms } from "./Timetable";
import { useWorkspace } from "./Workspace";
import { Button } from "@/components/ui/button";

export function Readings() {
  const { campus, campusId, manager, refresh, notify, version } = useWorkspace();
  const rooms = useCampusRooms();
  const zone = campus?.timeZone ?? "UTC";
  const [selection, select] = useState("");
  const [day, setDay] = useState("");
  const [source, setSource] = useState("");
  const [mode, setMode] = useState<"meter" | "estimate" | null>(null);
  const [busy, setBusy] = useState(false);
  const roomId = rooms.some(room => room.id === selection) ? selection : rooms[0]?.id;
  const date = day || dateAt(zone, -1);
  const readingSource = source || (campus?.synthetic ? "synthetic" : "measured");
  const readings = useQuery<Reading[]>(roomId ? `energy/readings?${new URLSearchParams({ campusId, roomId, date, source: readingSource })}` : null, version);
  const occupancy = useQuery<Occupancy[]>(roomId && mode === "meter" ? `timetable/occupancy/${roomId}?date=${date}` : null, version);
  if (!roomId) return null;
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setBusy(true);
    const form = new FormData(event.currentTarget);
    try {
      if (mode === "estimate") {
        const result = await send<{ hours: number }>("energy/estimate", "POST", { roomId, date });
        setSource("estimated"); notify(`Saved ${result.hours} estimated room-hours.`);
      } else {
        await send("energy/readings", "POST", { roomId, hour: form.get("hour"), source: "measured",
          hvacKwh: Number(form.get("hvacKwh")), lightingKwh: Number(form.get("lightingKwh")),
          equipmentKwh: Number(form.get("equipmentKwh")), indoorC: form.get("indoorC") ? Number(form.get("indoorC")) : null });
        setSource("measured"); notify("Meter reading saved.");
      }
      setMode(null); refresh();
    } catch (error) { notify((error as Error).message, true); }
    finally { setBusy(false); }
  }
  return <Panel title="Hourly room readings" description={zone} action={manager && <div className="flex flex-wrap gap-2">
    <Button size="sm" variant="outline" onClick={() => setMode(mode === "estimate" ? null : "estimate")}>Estimate day</Button>
    <Button size="sm" onClick={() => setMode(mode === "meter" ? null : "meter")}>Record meter reading</Button>
  </div>}>
    <div className="ww-panel-body flex flex-wrap items-end gap-3">
      <Field label="Hourly readings room"><select className={field} value={roomId} onChange={event => select(event.target.value)}>
        {rooms.map(room => <option key={room.id} value={room.id}>{room.label}</option>)}
      </select></Field>
      <Field label="Reading date"><input className={field} type="date" value={date} onChange={event => setDay(event.target.value)}/></Field>
      <Field label="Hourly data source"><select className={field} value={readingSource} onChange={event => setSource(event.target.value)}>
        {["measured", "estimated", "simulated", "synthetic"].map(item => <option key={item} value={item}>{item}</option>)}
      </select></Field>
    </div>
    {mode && <form className="ww-form" onSubmit={save}>
      {mode === "estimate" ? <p className="col-span-full text-sm text-slate-600">
        WattWise estimates occupied loads from the timetable or recorded occupancy and equipment ratings. It uses 65% HVAC, full lighting, 80% computer and 65% other load when occupied, with 3% computer and 5% other standby load when empty.
      </p> : <>
        <Field label="Meter hour"><select className={field} name="hour" required defaultValue="">
          <option value="">Select local hour</option>{occupancy.data?.map(hour => <option key={hour.hour} value={hour.hour}>{time(hour.hour, zone)}</option>)}</select></Field>
        {([["hvacKwh", "HVAC kWh"], ["lightingKwh", "Lighting kWh"], ["equipmentKwh", "Equipment kWh"]] as const).map(([key, label]) =>
          <Field key={key} label={label}><input className={field} name={key} type="number" min={0} max={1000000} step="any" required/></Field>)}
        <Field label="Indoor temperature (optional °C)"><input className={field} name="indoorC" type="number" min={-40} max={85} step="any"/></Field>
        <div className="col-span-full"><Feedback error={occupancy.error} loading={occupancy.loading}/></div>
      </>}
      <div className="col-span-full flex gap-2"><Busy busy={busy}>{mode === "estimate" ? "Save daily estimate" : "Save measured reading"}</Busy>
        <Button type="button" variant="outline" onClick={() => setMode(null)}>Cancel</Button></div>
    </form>}
    <Feedback loading={readings.loading} error={readings.error}><Table rows={readings.data ?? []} rowKey={row => row.id} columns={[
      { title: "Local hour", render: row => time(row.hour, zone) }, { title: "Source", render: row => <Badge>{row.source}</Badge> },
      { title: "HVAC kWh", render: row => number(row.hvacKwh, 3) }, { title: "Lighting kWh", render: row => number(row.lightingKwh, 3) },
      { title: "Equipment kWh", render: row => number(row.equipmentKwh, 3) },
      { title: "Total kWh", render: row => number(row.hvacKwh + row.lightingKwh + row.equipmentKwh, 3) },
      { title: "Indoor °C", render: row => row.indoorC === null ? "—" : number(row.indoorC) }
    ]}/></Feedback>
  </Panel>;
}
