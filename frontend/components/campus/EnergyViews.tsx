"use client";

import Link from "next/link";
import { useState } from "react";
import { Activity, Building2, CircleDollarSign, Leaf, Thermometer, TrendingDown, Zap } from "lucide-react";
import { Area, AreaChart, Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { type Cell, type EnergyGroup, type Summary, dateAt, number, proxy, time, unit } from "@/lib/campus";
import { Badge, Download, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { useWorkspace } from "./Workspace";
import { Readings } from "./Readings";

export function EnergyView({ mode }: { mode: "overview" | "analytics" | "reports" }) {
  const { campus } = useWorkspace();
  if (!campus) return <Panel title="Campus data"><Feedback empty="Create a campus in Settings or load the synthetic demonstration campus."/></Panel>;
  return <EnergySelection key={campus.id} mode={mode}/>;
}

function EnergySelection({ mode }: { mode: "overview" | "analytics" | "reports" }) {
  const { campus, buildings, floors, rooms, version } = useWorkspace();
  const zone = campus!.timeZone;
  const [from, setFrom] = useState(dateAt(zone, -28));
  const [to, setTo] = useState(dateAt(zone, -1));
  const [building, setBuilding] = useState("");
  const [floor, setFloor] = useState("");
  const [room, setRoom] = useState("");
  const [source, setSource] = useState(campus!.synthetic ? "synthetic" : "measured");
  const [trend, setTrend] = useState<"daily" | "monthly">("daily");
  const query = new URLSearchParams({ campusId: campus!.id, from, to, source });
  if (building) query.set("buildingId", building);
  if (floor) query.set("floorId", floor);
  if (room) query.set("roomId", room);
  const rangeOkay = Boolean(from && to && from <= to && Date.parse(to) - Date.parse(from) < 366 * 86400000);
  const summary = useQuery<Summary>(mode !== "reports" && rangeOkay ? `energy?${query}` : null, version);
  const result = summary.data;
  const choices = buildings.filter(item => item.campusId === campus!.id);
  return <>
    <div className="ww-filters">
      <Field label="From"><input className={field} type="date" value={from} max={to} onChange={event => setFrom(event.target.value)}/></Field>
      <Field label="Through"><input className={field} type="date" value={to} min={from} onChange={event => setTo(event.target.value)}/></Field>
      <Field label="Building"><select className={field} value={building} onChange={event => { setBuilding(event.target.value); setFloor(""); setRoom(""); }}><option value="">All buildings</option>
        {choices.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}</select></Field>
      {mode !== "overview" && <><Field label="Floor"><select className={field} value={floor} disabled={!building} onChange={event => { setFloor(event.target.value); setRoom(""); }}><option value="">All floors</option>
        {floors.filter(item => item.buildingId === building).map(item => <option key={item.id} value={item.id}>{item.name}</option>)}</select></Field>
      <Field label="Room"><select className={field} value={room} disabled={!floor} onChange={event => setRoom(event.target.value)}><option value="">All rooms</option>
        {rooms.filter(item => item.floorId === floor).map(item => <option key={item.id} value={item.id}>{item.number} · {item.name}</option>)}</select></Field></>}
      <Field label="Reading source"><select className={field} value={source} onChange={event => setSource(event.target.value)}>
        {["measured", "estimated", "simulated", "synthetic"].map(value => <option key={value} value={value}>{value[0].toUpperCase() + value.slice(1)}</option>)}</select></Field>
    </div>
    <Feedback error={!rangeOkay ? "Choose a date range of up to 366 days." : summary.error} loading={summary.loading}>
      {mode === "reports" && <Panel title="Energy and sustainability exports" description={`${source} readings · ${campus!.currency} · ${zone}`}>
        <Table rows={[
          ["campus", "Campus energy consumption"], ["buildings", "Building energy performance"], ["floors", "Floor energy consumption"], ["rooms", "Room energy consumption"],
          ["savings", "Monthly projected savings"], ["carbon", "Carbon emission estimates"], ["anomalies", "Energy anomaly summary"]
        ]} rowKey={row => row[0]} columns={[
          { title: "Report", render: row => row[1] },
          { title: "Download", render: row => <div className="flex gap-2">{["csv", "pdf"].map(format =>
            <Download key={format} href={`${proxy}reports/${row[0] === "anomalies" ? "anomalies" : `energy/${row[0]}`}/${format}?${query}`}>{format.toUpperCase()}</Download>)}</div> }
        ]}/>
        <div className="ww-panel-body flex flex-wrap gap-4"><Link className="ww-link" href="/dashboard/recommendations">HVAC schedule exports</Link><Link className="ww-link" href="/dashboard/performance">Model evaluation exports</Link></div>
      </Panel>}
      {result && <>
        <Metrics summary={result}/>
        {mode === "overview" ? <>
          <div className="ww-two">
            <Panel title="Hourly demand forecast" description={`Predicted kWh · ${result.forecastDate} · ${zone}`} action={<Badge tone="green">Predicted</Badge>}>
              {result.forecast.some(hour => hour.predictedKwh !== null)
                ? <DemandChart summary={result}/> : <Feedback empty="Historical readings at matching weekdays and hours are needed for a forecast."/>}
            </Panel>
            <Panel title="Energy by building" description={`Electricity consumption · ${source}`}><BuildingChart rows={result.buildings}/></Panel>
          </div>
          <div className="ww-two">
            <Panel title="Occupancy heatmap" description={`People per room-hour · ${result.forecastDate} · ${zone}`} action={<Link className="ww-link" href="/dashboard/timetable">Timetable</Link>}>
              <Heatmap cells={result.occupancy} zone={zone}/>
            </Panel>
            <Panel title="Campus building explorer" description="Select a building in the campus digital twin" action={<Link className="ww-link" href="/dashboard/twin">Open twin</Link>}>
              <div className="ww-massing">{choices.length ? choices.filter(item => !building || item.id === building).map(item =>
                <Link key={item.id} href={`/dashboard/twin?building=${item.id}`} className="ww-mass"><Building2 size={26}/><strong>{item.name}</strong>
                  <span>{floors.filter(level => level.buildingId === item.id).length} floors</span></Link>) : <Feedback empty="No campus buildings registered."/>}</div>
            </Panel>
          </div>
          <div className="ww-two">
            <Panel title="Recent energy alerts" action={<Link className="ww-link" href="/dashboard/anomalies">View alerts</Link>}>
              <Feedback empty={!result.alerts.length ? "No alerts in the selected date range and reading source." : undefined}>
                <ul className="ww-list">{result.alerts.map(alert => <li key={alert.id}><Badge tone={alert.severity === "high" ? "red" : "amber"}>{alert.severity}</Badge><div><strong>{alert.kind}</strong><p>{alert.evidence}</p></div></li>)}</ul>
              </Feedback>
            </Panel>
            <Panel title="Recommended actions" action={<Link className="ww-link" href="/dashboard/recommendations">Review actions</Link>}>
              <Feedback empty={!result.recommendations.length ? "No room recommendations for the selected dates." : undefined}>
                <ul className="ww-list">{result.recommendations.map(item => <li key={item.id}><Badge tone="green">{item.status}</Badge><div>
                  <strong>{rooms.find(room => room.id === item.roomId)?.name ?? "Room"} · {item.date}</strong><p>{unit(item.baselineKwh - item.optimizedKwh, "kWh")} projected change</p>
                </div></li>)}</ul>
              </Feedback>
            </Panel>
          </div>
        </> : <>
          <Panel title="Energy trends" description={`HVAC, lighting, and equipment · ${source}`} action={<select aria-label="Trend period" className={field} value={trend}
            onChange={event => setTrend(event.target.value as "daily" | "monthly")}><option value="daily">Daily</option><option value="monthly">Monthly</option></select>}>
            <Trend rows={result[trend]}/>
          </Panel>
          {([["Building totals", result.buildings], ["Floor totals", result.floors], ["Room totals", result.rooms]] as const).map(([title, rows]) =>
            <Panel key={title} title={title}><Table rows={rows} rowKey={row => row.key} search={row => row.name} columns={[
              { title: "Location", render: row => row.name }, { title: "HVAC kWh", render: row => number(row.energy.hvacKwh) },
              { title: "Lighting kWh", render: row => number(row.energy.lightingKwh) }, { title: "Equipment kWh", render: row => number(row.energy.equipmentKwh) },
              { title: "Total kWh", render: row => number(row.energy.kwh) }, { title: `Cost (${result.currency})`, render: row => number(row.energy.cost) },
              { title: "Carbon kg", render: row => number(row.energy.carbonKg) }
            ]}/></Panel>)}
        </>}
      </>}
    </Feedback>
    {mode === "analytics" && <Readings/>}
  </>;
}

function Metrics({ summary }: { summary: Summary }) {
  const figures = [
    { label: "Electricity consumption", value: summary.total.readingCount ? unit(summary.total.kwh, "kWh") : "—", detail: `${summary.source} readings`, icon: Zap },
    { label: "Predicted daily demand", value: summary.predictedDailyKwh == null ? "—" : unit(summary.predictedDailyKwh, "kWh"), detail: summary.forecastDate, icon: Activity },
    { label: "Projected energy savings", value: summary.recommendations.length ? unit(summary.savingsKwh, "kWh") : "—", detail: "Simulated recommendations", icon: TrendingDown },
    { label: "Projected cost savings", value: summary.recommendations.length ? unit(summary.savingsCost, summary.currency) : "—", detail: "Simulated recommendations", icon: CircleDollarSign },
    { label: "Projected carbon savings", value: summary.recommendations.length ? unit(summary.savingsCarbonKg, "kg CO₂e") : "—", detail: "Simulated recommendations", icon: Leaf },
    { label: "Thermal comfort compliance", value: summary.occupiedHours ? `${number(100 * summary.comfortableHours / summary.occupiedHours)}%` : "—", detail: "Simulated occupied hours", icon: Thermometer }
  ];
  return <div className="ww-metrics">{figures.map(({ icon: Icon, label, value, detail }) => <article key={label} className="ww-metric">
    <div><span className="ww-metric-icon"><Icon size={17}/></span><h2>{label}</h2></div><strong>{value}</strong><p>{detail}</p>
  </article>)}</div>;
}

function DemandChart({ summary }: { summary: Summary }) {
  return <div className="ww-chart" aria-label="Hourly predicted energy chart"><ResponsiveContainer width="100%" height="100%">
    <AreaChart data={summary.forecast.map(hour => ({ ...hour, label: time(hour.hour, summary.timeZone) }))} margin={{ top: 12, right: 12, left: -8, bottom: 0 }}>
      <CartesianGrid vertical={false} stroke="#e6eee9" strokeDasharray="4 4"/><XAxis dataKey="label" tickLine={false} axisLine={false} tick={{ fontSize: 11 }} minTickGap={28}/>
      <YAxis tickLine={false} axisLine={false} tick={{ fontSize: 11 }}/><Tooltip formatter={(value: number) => unit(value, "kWh")}/>
      <Area name="Predicted demand" dataKey="predictedKwh" type="monotone" stroke="#128065" strokeWidth={2.5} fill="#d9f1e8" isAnimationActive={false}/>
    </AreaChart>
  </ResponsiveContainer></div>;
}

function BuildingChart({ rows }: { rows: EnergyGroup[] }) {
  if (!rows.length) return <Feedback empty="No readings for the selected buildings."/>;
  return <div className="ww-chart" aria-label="Building energy comparison"><ResponsiveContainer width="100%" height="100%">
    <BarChart data={rows.map(group => ({ label: group.name, kwh: group.energy.kwh }))} margin={{ top: 12, right: 8, left: 0 }}>
      <CartesianGrid vertical={false} stroke="#e6eee9" strokeDasharray="4 4"/><XAxis dataKey="label" tickLine={false} axisLine={false} tick={{ fontSize: 11 }} tickFormatter={label => String(label).slice(0, 18)}/>
      <YAxis tickLine={false} axisLine={false} tick={{ fontSize: 11 }}/><Tooltip formatter={(value: number) => unit(value, "kWh")}/>
      <Bar name="Energy" dataKey="kwh" fill="#238570" radius={[4, 4, 0, 0]} maxBarSize={48} isAnimationActive={false}/>
    </BarChart>
  </ResponsiveContainer></div>;
}

function Trend({ rows }: { rows: EnergyGroup[] }) {
  if (!rows.length) return <Feedback empty="No source readings in this period."/>;
  return <div className="ww-chart" aria-label="Energy usage trend"><ResponsiveContainer width="100%" height="100%">
    <BarChart data={rows.map(row => ({ date: row.name, ...row.energy }))} margin={{ top: 10, right: 15, left: 0 }}>
      <CartesianGrid vertical={false} stroke="#e6eee9" strokeDasharray="4 4"/><XAxis dataKey="date" tickLine={false} axisLine={false} tick={{ fontSize: 11 }} minTickGap={25}/>
      <YAxis tickLine={false} axisLine={false} tick={{ fontSize: 11 }}/><Tooltip formatter={(value: number) => unit(value, "kWh")}/><Legend/>
      <Bar name="HVAC" dataKey="hvacKwh" stackId="energy" fill="#167258" isAnimationActive={false}/>
      <Bar name="Lighting" dataKey="lightingKwh" stackId="energy" fill="#4eb99a" isAnimationActive={false}/>
      <Bar name="Equipment" dataKey="equipmentKwh" stackId="energy" fill="#abc9b9" isAnimationActive={false}/>
    </BarChart>
  </ResponsiveContainer></div>;
}

function Heatmap({ cells, zone }: { cells: Cell[]; zone: string }) {
  const [page, setPage] = useState(0);
  if (!cells.length) return <Feedback empty="Register rooms to view hourly occupancy."/>;
  const hours = [...new Set(cells.map(cell => cell.hour))];
  const rooms = [...new Map(cells.map(cell => [cell.roomId, cell.room]))];
  const pages = Math.ceil(rooms.length / 7);
  const index = Math.min(page, pages - 1);
  const maximum = cells.reduce((peak, cell) => Math.max(peak, cell.occupants), 1);
  return <div className="ww-panel-body"><div className="overflow-auto"><table className="ww-heat"><thead><tr><th scope="col">Room</th>
    {hours.map(hour => <th key={hour} scope="col">{time(hour, zone).slice(0, 2)}</th>)}</tr></thead><tbody>
    {rooms.slice(index * 7, index * 7 + 7).map(([id, label]) => <tr key={id}><th scope="row">{label}</th>{cells.filter(cell => cell.roomId === id).map(cell =>
      <td key={cell.hour}><span tabIndex={0} title={`${time(cell.hour, zone)} · ${cell.occupants} people · ${cell.source}`}
        aria-label={`${time(cell.hour, zone)}, ${cell.occupants} people, ${cell.source}`}
        style={{ backgroundColor: cell.occupants ? `rgba(18,128,101,${0.25 + 0.75 * cell.occupants / maximum})` : "#edf4ef" }}/></td>)}</tr>)}
  </tbody></table></div><div className="mt-3 flex items-center justify-between text-xs text-slate-600"><span>0–{maximum} people · hover for source</span>
    {pages > 1 && <div className="flex items-center gap-3"><button className="ww-link disabled:opacity-40" disabled={!index} onClick={() => setPage(index - 1)}>Previous</button>
      <span>{index + 1} / {pages}</span><button className="ww-link disabled:opacity-40" disabled={index + 1 === pages} onClick={() => setPage(index + 1)}>Next</button></div>}
  </div></div>;
}
