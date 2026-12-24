"use client";

import { useState, type FormEvent } from "react";
import dynamic from "next/dynamic";
import { Button } from "@/components/ui/button";
import { buildingName, proxy, send, unit } from "@/lib/campus";
import { Badge, Busy, Download, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { useWorkspace } from "./Workspace";

const Analytics = dynamic(() => import("@/components/Analytics").then(module => module.Analytics), { ssr: false });

type Result = { scenarioId: string; baselineEnergyKwh: number; optimizedEnergyKwh: number; predictedIndoorC: number; hvacStartHour: number; hvacEndHour: number; occupancyBasedLighting: boolean; modelSource: string; limitations: string[] };
type Saved = { id: string; name: string; createdAt: string; buildingId: string; isApproved: boolean; resultJson: string };

export function Scenarios() {
  const { buildings, manager, version, refresh, notify } = useWorkspace();
  const saved = useQuery<Saved[]>("scenarios", version);
  const [result, setResult] = useState<Result>();
  const [busy, setBusy] = useState(false);
  const [reviewing, setReviewing] = useState("");
  const current: Result | undefined = result ?? (saved.data?.[0] ? JSON.parse(saved.data[0].resultJson) as Result : undefined);
  async function simulate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setBusy(true);
    const form = new FormData(event.currentTarget);
    try {
      const inputs = Object.fromEntries(["outdoorPeakC", "initialIndoorC", "occupants", "targetC", "minComfortC", "maxComfortC"].map(name => [name, Number(form.get(name))]));
      setResult(await send<Result>("scenarios", "POST", { ...inputs, buildingId: form.get("buildingId"), name: form.get("name") }));
      refresh(); notify("Scenario calculated.");
    } catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  async function review(row: Saved) {
    setReviewing(row.id);
    try {
      await send(`scenarios/${row.id}/approval`, "PATCH", !row.isApproved);
      refresh();
      notify(row.isApproved ? "Scenario approval removed." : "Scenario approved.");
    } catch (error) {
      notify((error as Error).message, true);
    } finally {
      setReviewing("");
    }
  }
  return <>
    {manager && <Panel title="Building scenario inputs" description="Single-zone building projection">
      {!buildings.length ? <Feedback empty="Register a building to run a scenario."/> : <form className="ww-form" onSubmit={simulate}>
        <Field label="Building"><select className={field} name="buildingId" required defaultValue=""><option value="" disabled>Select building</option>
          {buildings.map(item => <option value={item.id} key={item.id}>{buildingName(item)}</option>)}</select></Field>
        <Field label="Scenario name"><input className={field} name="name" defaultValue="Comfort-first day" maxLength={160} required/></Field>
        {([
          ["outdoorPeakC", "Outdoor peak temperature (C)", 15, 50, 38], ["initialIndoorC", "Initial indoor temperature (°C)", 15, 40, 25],
          ["occupants", "Occupants", 0, 100000, 100], ["targetC", "Target setpoint (°C)", 18, 32, 23],
          ["minComfortC", "Minimum comfort (°C)", 18, 30, 22], ["maxComfortC", "Maximum comfort (°C)", 19, 32, 26]
        ] as const).map(([name, label, min, max, initial]) => <Field label={label} key={name}><input className={field} name={name} type="number"
          min={min} max={max} defaultValue={initial} step={name === "occupants" ? 1 : 0.1} required/></Field>)}
        <div className="col-span-full"><Busy busy={busy}>Optimize scenario</Busy></div>
      </form>}
    </Panel>}
    <Panel title="Scenario comparison" action={<Badge tone="green">Simulated</Badge>}>
      {current ? <div className="ww-panel-body">
        <Analytics rows={[{ name: "Daily", baseline: current.baselineEnergyKwh, optimized: current.optimizedEnergyKwh }]}/>
        <dl className="ww-details mt-4"><dt>Energy reduction</dt><dd>{unit(current.baselineEnergyKwh - current.optimizedEnergyKwh, "kWh")}</dd>
          <dt>Projected indoor temperature</dt><dd>{unit(current.predictedIndoorC, "°C")}</dd><dt>Recommended HVAC window</dt><dd>{current.hvacStartHour}:00–{current.hvacEndHour}:00</dd>
          <dt>Occupancy-based lighting</dt><dd>{current.occupancyBasedLighting ? "Recommended" : "Standard schedule"}</dd></dl>
        <p className="mt-4 text-sm text-slate-600">Model: {current.modelSource}. {current.limitations.join(" ")}</p>
      </div> : <Feedback empty="Run a scenario to compare baseline and optimized energy."/>}
    </Panel>
    <Panel title="Saved scenarios" action={<Download href={`${proxy}reports/scenarios.csv`}>CSV</Download>}>
      <Feedback loading={saved.loading} error={saved.error}><Table rows={saved.data ?? []} rowKey={row => row.id} search={row => row.name} columns={[
        { title: "Name", render: row => <button className="ww-link" onClick={() => setResult(JSON.parse(row.resultJson) as Result)}>{row.name}</button> },
        { title: "Building", render: row => buildings.find(item => item.id === row.buildingId)?.name ?? row.buildingId },
        { title: "Created", render: row => new Date(row.createdAt).toLocaleString() },
        { title: "Status", render: row => row.isApproved ? "Approved" : "Unapproved" },
        ...(manager ? [{ title: "Review", render: (row: Saved) =>
          <Button size="sm" variant="outline" disabled={reviewing !== ""} onClick={() => review(row)}>
            {row.isApproved ? "Remove approval" : "Approve scenario"}
          </Button>
        }] : [])
      ]}/></Feedback>
    </Panel>
  </>;
}
