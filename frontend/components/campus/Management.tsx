"use client";

import { type FormEvent, useState } from "react";
import Link from "next/link";
import { Bell, Check, Database } from "lucide-react";
import { Button } from "@/components/ui/button";
import ModelTools from "@/components/ModelTools";
import { number, proxy, send } from "@/lib/campus";
import { Badge, Busy, Download, Feedback, Field, Panel, Table, field, useQuery } from "./controls";
import { useWorkspace } from "./Workspace";

type NotificationItem = { id: string; kind: string; title: string; detail: string; createdAt: string; readAt: string | null; acknowledgedAt: string | null };
type Upcoming = { id: string; start: string; room: string; subject: string; kind: string; occupants: number };
export function Notifications() {
  const { notify, version, refresh } = useWorkspace();
  const [unread, setUnread] = useState(false);
  const [kind, setKind] = useState("");
  const [pending, setPending] = useState("");
  const notifications = useQuery<NotificationItem[]>(`notifications?unread=${unread}${kind ? `&kind=${encodeURIComponent(kind)}` : ""}`, version);
  const all = useQuery<NotificationItem[]>(kind || unread ? "notifications" : null, version);
  const upcoming = useQuery<Upcoming[]>("notifications/upcoming", version);
  const kinds = [...new Set((all.data ?? notifications.data ?? []).map(entry => entry.kind))].sort();
  async function update(id: string, status: string) {
    setPending(id);
    try { await send(`notifications/${id}`, "PATCH", { status }); refresh(); notify("Notification updated."); }
    catch (error) { notify((error as Error).message, true); }
    finally { setPending(""); }
  }
  return <>
    <div className="ww-filters">
      <Field label="Notification category"><select className={field} value={kind} onChange={event => setKind(event.target.value)}>
        <option value="">All categories</option>{kinds.map(item => <option key={item} value={item}>{item}</option>)}
      </select></Field>
      <Field label="Read status"><select className={field} value={unread ? "unread" : "all"} onChange={event => setUnread(event.target.value === "unread")}>
        <option value="all">All notifications</option><option value="unread">Unread only</option>
      </select></Field>
    </div>
    <Panel title="Notification inbox" action={<Bell size={19} className="text-forest"/>}>
      <Feedback loading={notifications.loading} error={notifications.error}>
        <Table rows={notifications.data ?? []} rowKey={row => row.id} search={row => `${row.title} ${row.detail} ${row.kind}`} columns={[
          { title: "Notification", render: row => <><strong>{row.title}</strong><p className="mt-1 text-slate-600">{row.detail}</p></> },
          { title: "Category", render: row => row.kind }, { title: "Received", render: row => new Date(row.createdAt).toLocaleString() },
          { title: "State", render: row => <Badge tone={row.acknowledgedAt ? "green" : ""}>{row.acknowledgedAt ? "acknowledged" : row.readAt ? "read" : "unread"}</Badge> },
          { title: "Actions", render: row => <div className="flex gap-2"><Button size="sm" variant="outline" disabled={pending === row.id}
            onClick={() => update(row.id, row.readAt ? "unread" : "read")}>{row.readAt ? "Mark unread" : "Mark read"}</Button>
            {!row.acknowledgedAt && <Button size="sm" variant="ghost" disabled={pending === row.id} onClick={() => update(row.id, "acknowledged")}><Check size={14}/>Acknowledge</Button>}</div> }
        ]}/>
      </Feedback>
    </Panel>
    <Panel title="Upcoming operating schedules" description="Classes and special events starting in the next 24 hours. Times are shown in your browser time zone.">
      <Feedback loading={upcoming.loading} error={upcoming.error}>
        <Table rows={upcoming.data ?? []} rowKey={row => `${row.id}:${row.start}`} columns={[
          { title: "Starts", render: row => new Date(row.start).toLocaleString() }, { title: "Room", render: row => row.room },
          { title: "Subject or event", render: row => row.subject }, { title: "Occupants", render: row => row.occupants }
        ]}/>
      </Feedback>
    </Panel>
  </>;
}

type User = { id: string; email: string; displayName: string; roles?: string[] };
const roles = ["viewer", "facility_manager", "administrator"];
export function Users() {
  const { notify, refresh, version, admin } = useWorkspace();
  const list = useQuery<User[]>(admin ? "users" : null, version);
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState("");
  const [adding, setAdding] = useState(false);
  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); setBusy(true);
    try {
      await send("users", "POST", Object.fromEntries(new FormData(event.currentTarget)));
      setAdding(false); refresh(); notify("User created.");
    } catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  async function update(event: FormEvent<HTMLFormElement>, id: string) {
    event.preventDefault(); setBusy(true);
    const role = new FormData(event.currentTarget).get("role");
    try { await send(`users/${id}/role`, "PATCH", { role }); setEditing(""); refresh(); notify("User role updated."); }
    catch (error) { notify((error as Error).message, true); } finally { setBusy(false); }
  }
  return <Panel title="Campus access" action={<Button size="sm" onClick={() => setAdding(!adding)}>{adding ? "Cancel" : "Add user"}</Button>}>
    {adding && <form className="ww-form" onSubmit={create}>
      <Field label="Display name"><input className={field} name="displayName" maxLength={120} required/></Field>
      <Field label="Email"><input className={field} name="email" type="email" required/></Field>
      <Field label="Temporary password"><input className={field} name="password" type="password" autoComplete="new-password" minLength={12} required/></Field>
      <Field label="Role"><select className={field} name="role">{roles.map(role => <option value={role} key={role}>{role.replaceAll("_", " ")}</option>)}</select></Field>
      <div className="flex items-end"><Busy busy={busy}>Create user</Busy></div>
    </form>}
    <Feedback loading={list.loading} error={list.error}><Table rows={list.data ?? []} rowKey={row => row.id} search={row => `${row.displayName} ${row.email}`} columns={[
      { title: "Display name", render: row => row.displayName }, { title: "Email", render: row => row.email },
      { title: "Roles", render: row => row.roles?.map(role => role.replaceAll("_", " ")).join(", ") || "—" },
      { title: "Actions", render: row => editing === row.id ? <form className="flex items-center gap-2" onSubmit={event => update(event, row.id)}>
        <select className={field} name="role" aria-label={`Role for ${row.displayName}`} defaultValue={row.roles?.[0] ?? "viewer"}>
          {roles.map(role => <option value={role} key={role}>{role.replaceAll("_", " ")}</option>)}
        </select><Button size="sm" disabled={busy}>Save</Button><Button size="sm" type="button" variant="ghost" onClick={() => setEditing("")}>Cancel</Button>
      </form> : <Button variant="outline" size="sm" onClick={() => setEditing(row.id)}>Change role</Button> }
    ]}/></Feedback>
  </Panel>;
}

type Metric = number | string | boolean | null | object;
type Evaluation = { datasetSource: string; createdAt: string; metrics: Record<string, Metric> };
export function Models({ mode }: { mode: "datasets" | "training" | "performance" }) {
  const { admin, version } = useWorkspace();
  const installed = useQuery<Evaluation | null>(mode === "performance" ? "reports/model/json" : null, version);
  const ashrae = useQuery<Evaluation | null>(mode === "performance" ? "reports/model/json?kind=ashrae" : null, version);
  const evaluation = useQuery<Record<string, Metric>>(mode === "performance" ? "intelligence/anomaly-evaluation" : null);
  if (mode === "training") return <ModelTools isAdmin={admin}/>;
  if (mode === "datasets") return <Panel title="Dataset templates" description="Use the available headers to prepare imports. Demo readings and the thermal sample are synthetic." action={<Database size={19} className="text-forest"/>}>
    <ul className="ww-list">
      {[
        ["Campus timetable", `${proxy}timetable/template`], ["Thermal training sample", "/wattwise-synthetic-sample.csv"],
        ["ASHRAE meter readings", "/templates/ashrae-train.csv"], ["ASHRAE weather", "/templates/ashrae-weather.csv"], ["ASHRAE building metadata", "/templates/ashrae-metadata.csv"]
      ].map(([label, href]) => <li key={label}><span>{label}</span><Download href={href}>CSV</Download></li>)}
    </ul><div className="ww-panel-body"><Link className="ww-link" href="/dashboard/training">Open model training</Link></div>
  </Panel>;
  const flatten = (values?: Record<string, Metric>) => Object.entries(values ?? {}).filter(([key]) => key !== "recent").map(([key, value]) => ({ key, value }));
  const columns = [
    { title: "Metric", render: (row: { key: string; value: Metric }) => row.key.replaceAll("_", " ").replace(/([a-z])([A-Z])/g, "$1 $2") },
    { title: "Value", render: (row: { key: string; value: Metric }) => typeof row.value === "number" ? number(row.value, 4)
      : row.value && typeof row.value === "object" ? JSON.stringify(row.value) : String(row.value ?? "—") }
  ];
  return <>
    <Panel title="Thermal model holdout performance" description={installed.data ? `${installed.data.datasetSource} · ${new Date(installed.data.createdAt).toLocaleString()}` : "Train a thermal model to save its holdout metrics."}
      action={installed.data && <div className="flex gap-2"><Download href={`${proxy}reports/model/csv`}>CSV</Download><Download href={`${proxy}reports/model/pdf`}>PDF</Download></div>}>
      <Feedback loading={installed.loading} error={installed.error} empty={!installed.data ? "No saved thermal evaluation." : undefined}>
        <Table rows={flatten(installed.data?.metrics)} rowKey={row => row.key} columns={columns}/>
      </Feedback>
    </Panel>
    <Panel title="ASHRAE forecast holdout performance" description={ashrae.data?.datasetSource ?? "Evaluate a meter and weather dataset to save forecast and baseline metrics."}
      action={ashrae.data && <div className="flex gap-2"><Download href={`${proxy}reports/model/csv?kind=ashrae`}>CSV</Download><Download href={`${proxy}reports/model/pdf?kind=ashrae`}>PDF</Download></div>}>
      <Feedback loading={ashrae.loading} error={ashrae.error} empty={!ashrae.data ? "No saved meter forecast evaluation." : undefined}>
        <Table rows={flatten(ashrae.data?.metrics)} rowKey={row => row.key} columns={columns}/>
      </Feedback>
    </Panel>
    <Panel title="Anomaly detector evaluation" description="Reproducible evaluation with independently generated energy profiles and injected load spikes."
      action={<div className="flex gap-2"><Download href={`${proxy}intelligence/anomaly-evaluation/csv`}>CSV</Download><Download href={`${proxy}intelligence/anomaly-evaluation/pdf`}>PDF</Download></div>}>
      <Feedback loading={evaluation.loading} error={evaluation.error}><Table rows={flatten(evaluation.data)} rowKey={row => row.key} columns={columns}/></Feedback>
    </Panel>
  </>;
}
