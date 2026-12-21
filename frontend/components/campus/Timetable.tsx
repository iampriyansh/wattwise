"use client";

import { type FormEvent, useState } from "react";
import { CalendarDays, Upload } from "lucide-react";
import { Button } from "@/components/ui/button";
import { type Occupancy, type Slot, dateAt, proxy, send, time } from "@/lib/campus";
import { Badge, Busy, Download, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { Records } from "./Inventory";
import { useWorkspace } from "./Workspace";

export function useCampusRooms() {
  const { campusId, buildings, floors, rooms } = useWorkspace();
  const campusBuildings = buildings.filter(item => item.campusId === campusId);
  const campusFloors = floors.filter(item => campusBuildings.some(building => building.id === item.buildingId));
  return rooms.filter(room => campusFloors.some(floor => floor.id === room.floorId)).map(room => {
    const floor = campusFloors.find(item => item.id === room.floorId)!;
    const building = campusBuildings.find(item => item.id === floor.buildingId)!;
    return { ...room, label: `${building.code} · ${room.number} ${room.name}` };
  });
}

export function Timetable() {
  const { campus, manager, version, refresh, notify } = useWorkspace();
  const rooms = useCampusRooms();
  const [selection, setSelection] = useState("");
  const [selectedDate, setDate] = useState("");
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState<Occupancy | null>(null);
  const roomId = rooms.some(room => room.id === selection) ? selection : rooms[0]?.id;
  const zone = campus?.timeZone ?? "UTC";
  const date = selectedDate || dateAt(zone);
  const timetable = useQuery<Slot[]>(roomId ? `timetable?roomId=${roomId}` : null, version);
  const occupancy = useQuery<Occupancy[]>(roomId ? `timetable/occupancy/${roomId}?date=${date}` : null, version);
  const weekdays = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
  const kinds = ["class", "event", "holiday"];
  if (!roomId) return <Panel title="Room schedules"><Feedback empty="Register a room before adding timetable entries."/></Panel>;
  const room = rooms.find(item => item.id === roomId)!;
  async function upload(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const form = event.currentTarget; setBusy(true);
    try {
      const rows = await send<Slot[]>("timetable/import", "POST", new FormData(form));
      form.reset(); refresh(); notify(`Imported ${rows.length} timetable entries.`);
    } catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  async function record(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!editing) return;
    const data = new FormData(event.currentTarget);
    setBusy(true);
    try {
      await send("timetable/occupancy", "POST", { roomId, hour: editing.hour, count: Number(data.get("count")), source: data.get("source") });
      setEditing(null); refresh(); notify("Occupancy recorded.");
    } catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  async function holiday(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setBusy(true);
    const form = event.currentTarget;
    const data = new FormData(form);
    try {
      const result = await send<Slot[]>("timetable/holidays", "POST",
        { campusId: campus?.id, date: data.get("date"), subject: data.get("subject") });
      form.reset(); refresh(); notify(`Saved the holiday for ${result.length} rooms.`);
    } catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  async function clear(hour: string) {
    try {
      await send(`timetable/occupancy/${roomId}?hour=${encodeURIComponent(hour)}`, "DELETE");
      refresh(); notify("Occupancy override cleared.");
    } catch (error) { notify((error as Error).message, true); }
  }
  return <>
    <div className="ww-filters">
      <Field label="Room"><select className={field} value={roomId} onChange={event => { setSelection(event.target.value); setEditing(null); }}>
        {rooms.map(item => <option key={item.id} value={item.id}>{item.label}</option>)}
      </select></Field>
      <Field label="Occupancy date"><input type="date" className={field} value={date} onChange={event => { setDate(event.target.value); setEditing(null); }}/></Field>
    </div>
    <Feedback loading={timetable.loading} error={timetable.error}>
      <Records<Slot> key={roomId} title="Timetable entries" singular="entry" path="timetable" rows={timetable.data ?? []} editable={manager}
        inputs={[
          { name: "roomId", label: "Room", options: rooms.map(item => ({ id: item.id, name: item.label })), initial: roomId },
          { name: "kind", label: "Entry type", options: kinds.map(item => ({ id: item, name: item })), initial: "class" },
          { name: "weekday", label: "Weekday", options: weekdays.map((item, index) => ({ id: String(index), name: item })), initial: "1" },
          { name: "date", label: "Date for a special event or holiday", type: "date", optional: true },
          { name: "subject", label: "Subject or event", maxLength: 160 }, { name: "faculty", label: "Faculty", maxLength: 160, optional: true },
          { name: "startMinute", label: "Start time", type: "time", initial: 540 }, { name: "endMinute", label: "End time", type: "time", initial: 600 },
          { name: "occupants", label: "Expected occupants", type: "number", min: 0, max: 100000, initial: room.capacity }
        ]} columns={["kind", "weekday", "date", "subject", "faculty", "startMinute", "endMinute", "occupants"]}
        payload={data => ({ ...data, weekday: Number(data.weekday), faculty: data.faculty ?? "",
          startMinute: data.kind === "holiday" ? 0 : data.startMinute, endMinute: data.kind === "holiday" ? 1440 : data.endMinute,
          occupants: data.kind === "holiday" ? 0 : data.occupants })}/>
    </Feedback>
    {manager && <Panel title="CSV timetable import" action={<Download href={`${proxy}timetable/template`}>CSV template</Download>}
      description="Use room IDs from the list below. Weekdays run from 0 (Sunday) to 6 (Saturday). Times are minutes after midnight.">
      <form className="ww-panel-body flex flex-wrap items-end gap-3" onSubmit={upload}>
        <Field label="Timetable CSV"><input className={field} name="file" type="file" accept=".csv,text/csv" required/></Field>
        <Busy busy={busy}><Upload size={15}/> Import timetable</Busy>
      </form>
      <details className="ww-panel-body pt-0"><summary className="cursor-pointer text-sm font-semibold">Room IDs</summary>
        <ul className="mt-3 space-y-1 text-xs">{rooms.map(item => <li key={item.id}>{item.label} <code>{item.id}</code></li>)}</ul>
      </details>
    </Panel>}
    {manager && <Panel title="Campus holiday" description="Suspend recurring classes across the registered campus rooms. Dated special events remain scheduled.">
      <form className="ww-panel-body flex flex-wrap items-end gap-3" onSubmit={holiday}>
        <Field label="Holiday name"><input className={field} name="subject" maxLength={160} required/></Field>
        <Field label="Holiday date"><input className={field} type="date" name="date" required defaultValue={date}/></Field>
        <Busy busy={busy}>Add campus holiday</Busy>
      </form>
    </Panel>}
    <Panel title="Hourly occupancy" description={`${date} · ${zone}`} action={<CalendarDays size={19} className="text-forest"/>}>
      {editing && <form className="ww-form" onSubmit={record}>
        <Field label={`Occupants at ${time(editing.hour, zone)}`}><input className={field} name="count" type="number" min={0} max={room.capacity} defaultValue={editing.effective} required/></Field>
        <Field label="Occupancy source"><select className={field} name="source"><option value="override">Manager override</option><option value="measured">Measured count</option></select></Field>
        <div className="flex items-end gap-2"><Busy busy={busy}>Save count</Busy><Button type="button" variant="outline" onClick={() => setEditing(null)}>Cancel</Button></div>
      </form>}
      <Feedback loading={occupancy.loading} error={occupancy.error}>
        <Table rows={occupancy.data ?? []} rowKey={row => row.hour} columns={[
          { title: "Local hour", render: row => time(row.hour, zone) }, { title: "Scheduled estimate", render: row => row.scheduled },
          { title: "Measured", render: row => row.measured ?? "—" }, { title: "Manager override", render: row => row.override ?? "—" },
          { title: "Effective", render: row => <>{row.effective} <Badge tone="green">{row.source}</Badge></> },
          ...(manager ? [{ title: "Actions", render: (row: Occupancy) => <div className="flex gap-2">
            <Button size="sm" variant="outline" onClick={() => setEditing(row)}>Record count</Button>
            {row.override !== null && <Button size="sm" variant="ghost" onClick={() => clear(row.hour)}>Clear override</Button>}
          </div> }] : [])
        ]}/>
      </Feedback>
    </Panel>
  </>;
}
