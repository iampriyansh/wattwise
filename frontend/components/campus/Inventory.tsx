"use client";

import { type FormEvent, useState } from "react";
import { Pencil, Plus, Trash2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { type Building, type Campus, type Equipment, type Floor, type Room, dateAt, send, time, unit } from "@/lib/campus";
import { Badge, Busy, Confirm, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { useWorkspace } from "./Workspace";

type RecordValue = string | number | boolean | null;
type RecordRow = { id: string } & Record<string, RecordValue>;
type Choice = { id: string; name: string };
type Input = { name: string; label: string; type?: string; options?: Choice[]; initial?: RecordValue; min?: number; max?: number; step?: number | "any"; optional?: boolean; maxLength?: number };
const options = (items: string[]): Choice[] => items.map(item => ({ id: item, name: item[0].toUpperCase() + item.slice(1) }));
const textInput = (name: string, label: string, maxLength = 120): Input => ({ name, label, maxLength });
const numeric = (name: string, label: string, min: number, max: number, initial: number, step: number | "any" = 1): Input =>
  ({ name, label, min, max, initial, step, type: "number" });

export function Inventory({ mode }: { mode: "buildings" | "rooms" | "equipment" | "settings" }) {
  const workspace = useWorkspace();
  const { campus, campuses, buildings, floors, rooms, manager, admin, version } = workspace;
  const campusBuildings = buildings.filter(item => item.campusId === campus?.id);
  const buildingIds = new Set(campusBuildings.map(item => item.id));
  const campusFloors = floors.filter(item => buildingIds.has(item.buildingId));
  const floorIds = new Set(campusFloors.map(item => item.id));
  const campusRooms = rooms.filter(item => floorIds.has(item.floorId));
  const roomIds = new Set(campusRooms.map(item => item.id));
  const equipment = useQuery<Equipment[]>(mode === "equipment" ? "assets/equipment" : null, version);
  const buildingOptions = campusBuildings.map(item => ({ id: item.id, name: `${item.code} · ${item.name}` }));
  const floorOptions = campusFloors.map(item => ({ id: item.id, name: `${campusBuildings.find(value => value.id === item.buildingId)?.code} · ${item.name}` }));
  const roomOptions = campusRooms.map(item => ({ id: item.id, name: `${item.number} · ${item.name} · ${floorOptions.find(floor => floor.id === item.floorId)?.name}` }));
  const canAdd = (list: Choice[]) => manager && list.length > 0;
  if (mode === "settings") return <>
    <Records<Campus> title="Campuses" singular="campus" path="assets/campuses" rows={campuses} editable={admin}
      inputs={[textInput("name", "Campus name", 160), { ...textInput("timeZone", "IANA time zone", 100), initial: "Asia/Kolkata" },
        numeric("latitude", "Latitude", -90, 90, 0, "any"), numeric("longitude", "Longitude", -180, 180, 0, "any"),
        { ...textInput("currency", "ISO currency code", 3), initial: "INR" },
        { name: "weatherEnabled", label: "Weather forecast", options: [{ id: "false", name: "Synthetic fallback" }, { id: "true", name: "Open-Meteo enabled" }], initial: false }]}
      columns={["name", "timeZone", "latitude", "longitude", "currency", "weatherEnabled"]}
      payload={data => ({ ...data, currency: String(data.currency).toUpperCase(), weatherEnabled: data.weatherEnabled === "true" })}/>
    {campus && <Weather key={campus.id} campus={campus}/>}
  </>;
  if (mode === "buildings") return <Records<Building> title="Building inventory" singular="building" path="buildings" editable={manager && campuses.length > 0}
    rows={campusBuildings} inputs={[
      { name: "campusId", label: "Campus", options: campuses, initial: campus?.id }, textInput("name", "Building name", 160),
      textInput("code", "Building code", 40), numeric("floorAreaM2", "Floor area (m2)", 1, 1000000, 2400, "any"),
      numeric("occupancyCapacity", "Occupancy capacity", 0, 100000, 250), numeric("openHour", "Opening hour", 0, 23, 8),
      numeric("closeHour", "Closing hour", 1, 24, 18), numeric("hvacCapacityKwh", "HVAC capacity per hour (kWh)", 0, 100000, 55, "any"),
      numeric("tariffPerKwh", "Tariff per kWh", 0, 100000, 8, "any"), numeric("carbonKgPerKwh", "Carbon factor (kg/kWh)", 0, 100, 0.7, "any")
    ]} columns={["code", "name", "floorAreaM2", "occupancyCapacity", "tariffPerKwh"]}
    payload={data => ({ ...data, campus: campuses.find(item => item.id === data.campusId)?.name ?? "" })}/>;
  if (mode === "rooms") return <>
    <Records<Floor> title="Floors" singular="floor" path="assets/floors" editable={canAdd(buildingOptions)} rows={campusFloors}
      inputs={[{ name: "buildingId", label: "Building", options: buildingOptions }, numeric("level", "Floor level", -20, 200, 0), textInput("name", "Floor name", 100)]}
      columns={["buildingId", "level", "name"]}/>
    <Records<Room> title="Rooms" singular="room" path="assets/rooms" editable={canAdd(floorOptions)} rows={campusRooms} inputs={[
      { name: "floorId", label: "Floor", options: floorOptions }, textInput("number", "Room number", 30), textInput("name", "Room name"),
      { name: "type", label: "Room type", options: options(["classroom", "lab", "library", "auditorium", "hostel", "office"]) },
      numeric("areaM2", "Floor area (m2)", 1, 100000, 64, "any"), numeric("capacity", "Maximum occupancy", 1, 100000, 55),
      numeric("openHour", "Opening hour", 0, 23, 8), numeric("closeHour", "Closing hour", 1, 24, 18),
      numeric("minComfortC", "Minimum comfort (°C)", 16, 31, 22, "any"), numeric("maxComfortC", "Maximum comfort (°C)", 17, 32, 26, "any")
    ]} columns={["number", "name", "floorId", "type", "capacity"]}/>
  </>;
  return <Feedback error={equipment.error} loading={equipment.loading}>
    <Records<Equipment> title="Equipment inventory" singular="equipment" path="assets/equipment" editable={canAdd(roomOptions)}
      rows={(equipment.data ?? []).filter(item => roomIds.has(item.roomId))} inputs={[
        { name: "roomId", label: "Room", options: roomOptions }, textInput("name", "Equipment name"),
        { name: "category", label: "Equipment category", options: options(["hvac", "lighting", "computer", "other"]) },
        numeric("quantity", "Quantity", 1, 10000, 1), numeric("ratedKw", "Rated power per unit (kW)", 0.001, 10000, 1, "any")
      ]} columns={["roomId", "name", "category", "quantity", "ratedKw"]}/>
  </Feedback>;
}

export function Records<T extends RecordRow>({ title, singular, path, rows, inputs, columns, editable, payload }: {
  title: string; singular: string; path: string; rows: T[]; inputs: Input[]; columns: string[]; editable: boolean;
  payload?: (data: Record<string, RecordValue>) => Record<string, RecordValue>;
}) {
  const { refresh, notify } = useWorkspace();
  const [editing, setEditing] = useState<T | "new" | null>(null);
  const [deleting, setDeleting] = useState<T | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const label = (key: string) => inputs.find(input => input.name === key)?.label ?? key;
  function value(row: T, key: string) {
    const input = inputs.find(item => item.name === key);
    if (input?.type === "time" && typeof row[key] === "number") return minuteLabel(row[key] as number);
    return input?.options?.find(option => option.id === String(row[key]))?.name ?? String(row[key] ?? "—");
  }
  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setBusy(true); setError("");
    const form = new FormData(event.currentTarget);
    const data = Object.fromEntries(inputs.map(input => {
      const raw = String(form.get(input.name) ?? "").trim();
      return [input.name, input.optional && !raw ? null : input.type === "number" ? Number(raw) :
        input.type === "time" ? Number(raw.slice(0, 2)) * 60 + Number(raw.slice(3, 5)) : raw];
    }));
    try {
      const id = editing && editing !== "new" ? editing.id : "";
      await send(path + (id ? `/${id}` : ""), id ? "PUT" : "POST", payload?.(data) ?? data);
      setEditing(null); refresh(); notify(`Saved ${singular}.`);
    } catch (exception) { setError((exception as Error).message); }
    finally { setBusy(false); }
  }
  async function remove() {
    if (!deleting) return;
    setBusy(true);
    try { await send(`${path}/${deleting.id}`, "DELETE"); setDeleting(null); refresh(); notify(`Deleted ${singular}.`); }
    catch (exception) { setDeleting(null); notify((exception as Error).message, true); }
    finally { setBusy(false); }
  }
  return <Panel title={title} action={editable && <Button type="button" size="sm" onClick={() => { setEditing("new"); setError(""); }}><Plus size={15}/> Add {singular}</Button>}>
    {editing && <form key={editing === "new" ? "new" : editing.id} className="ww-form" onSubmit={save}>
      {inputs.map(input => {
        const initial = editing === "new" ? input.initial ?? "" : editing[input.name] ?? "";
        return <Field key={input.name} label={input.label}>{input.options
          ? <select className={field} name={input.name} required={!input.optional} defaultValue={String(initial)}><option value="">Select {input.label.toLowerCase()}</option>
              {input.options.map(option => <option value={option.id} key={option.id}>{option.name}</option>)}</select>
          : <input className={field} name={input.name} type={input.type ?? "text"} required={!input.optional} maxLength={input.maxLength}
              defaultValue={input.type === "time" && typeof initial === "number" ? minuteLabel(Math.min(initial, 1439)) : String(initial)}
              min={input.min} max={input.max} step={input.step}/>}</Field>;
      })}
      {error && <div className="col-span-full"><Feedback error={error}/></div>}
      <div className="col-span-full flex gap-2"><Busy busy={busy}>Save {singular}</Busy>
        <Button variant="outline" type="button" onClick={() => setEditing(null)} disabled={busy}>Cancel</Button></div>
    </form>}
    <Table rows={rows} rowKey={row => row.id} search={row => columns.map(key => value(row, key)).join(" ")} columns={[
      ...columns.map(key => ({ title: label(key), render: (row: T) => value(row, key) })),
      ...(editable ? [{ title: "Actions", render: (row: T) => <div className="flex gap-1">
        <Button size="sm" variant="ghost" aria-label={`Edit ${singular} ${row.name ?? row.subject ?? row.id}`} onClick={() => { setEditing(row); setError(""); }}><Pencil size={15}/></Button>
        <Button size="sm" variant="ghost" aria-label={`Delete ${singular} ${row.name ?? row.subject ?? row.id}`} onClick={() => setDeleting(row)}><Trash2 size={15}/></Button>
      </div> }] : [])
    ]}/>
    {deleting && <Confirm title={`Delete ${singular}?`} detail="This operation permanently removes the selected record. Linked records can prevent deletion."
      busy={busy} onClose={() => setDeleting(null)} onConfirm={remove}/>}
  </Panel>;
}

function minuteLabel(minute: number) {
  return `${String(Math.floor(minute / 60)).padStart(2, "0")}:${String(minute % 60).padStart(2, "0")}`;
}

type WeatherHour = { hour: string; outdoorC: number; humidity: number; conditionCode: number | null; source: string };
function Weather({ campus }: { campus: Campus }) {
  const [date, setDate] = useState(dateAt(campus.timeZone));
  const forecast = useQuery<WeatherHour[]>(date ? `intelligence/weather/${campus.id}?date=${date}` : null);
  const condition = (code: number | null) => code === null ? "—" : code === 0 ? "Clear" : code <= 3 ? "Cloud cover" : code <= 48 ? "Fog" : code <= 67 ? "Rain or drizzle" : code <= 77 ? "Snow" : code <= 86 ? "Showers" : "Thunderstorm";
  return <Panel title="Weather forecast" description={`${campus.latitude}, ${campus.longitude} · ${campus.timeZone}`} action={<Field label="Forecast date">
    <input className={field} type="date" value={date} onChange={event => setDate(event.target.value)}/></Field>}>
    <Feedback loading={forecast.loading} error={forecast.error}><Table rows={forecast.data ?? []} rowKey={row => row.hour} columns={[
      { title: "Local hour", render: row => time(row.hour, campus.timeZone) }, { title: "Temperature", render: row => unit(row.outdoorC, "°C") },
      { title: "Humidity", render: row => unit(row.humidity, "%") }, { title: "Conditions", render: row => condition(row.conditionCode) },
      { title: "Source", render: row => <Badge tone={row.source.includes("synthetic") ? "amber" : "green"}>{row.source}</Badge> }
    ]}/></Feedback>
  </Panel>;
}
