"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { createContext, type ReactNode, useContext, useEffect, useState } from "react";
import { Activity, Bell, Building2, CalendarDays, ChevronRight, Cpu, Database, FileBarChart2, Gauge, Layers3, Leaf, LogOut, Menu, PanelLeftClose, ScanLine, Settings, Snowflake, Sparkles, Users, Zap } from "lucide-react";
import { type Building, type Campus, type CurrentUser, type Floor, type Room, send } from "@/lib/campus";
import { Button } from "@/components/ui/button";
import { Feedback, Toast, useQuery } from "./controls";

const groups = [
  { title: "Overview", items: [{ key: "", title: "Campus Dashboard", icon: Gauge }] },
  { title: "Campus Management", items: [
    { key: "buildings", title: "Buildings", icon: Building2 }, { key: "rooms", title: "Floors and Rooms", icon: Layers3 },
    { key: "equipment", title: "Equipment", icon: Cpu }, { key: "timetable", title: "Timetable", icon: CalendarDays }] },
  { title: "Energy Intelligence", items: [
    { key: "analytics", title: "Energy Analytics", icon: Activity }, { key: "twin", title: "Digital Twin", icon: ScanLine },
    { key: "hvac", title: "HVAC Optimization", icon: Snowflake }, { key: "scenarios", title: "Scenario Simulator", icon: Sparkles },
    { key: "anomalies", title: "Anomaly Detection", icon: Zap }] },
  { title: "Machine Learning", admin: true, items: [
    { key: "datasets", title: "Dataset Management", icon: Database }, { key: "training", title: "Model Training", icon: Sparkles },
    { key: "performance", title: "Model Performance", icon: Activity }] },
  { title: "Management", items: [
    { key: "recommendations", title: "Recommendations", icon: Leaf }, { key: "notifications", title: "Notifications", icon: Bell },
    { key: "reports", title: "Sustainability Reports", icon: FileBarChart2 }, { key: "users", title: "User Management", icon: Users, admin: true },
    { key: "settings", title: "Settings", icon: Settings }] }
];

const descriptions: Record<string, string> = {
  "": "Monitor energy, occupancy, and thermal performance across your campus.",
  buildings: "Manage buildings, operating hours, tariffs, and grid emission factors.",
  rooms: "Organize room inventory and configure occupancy and comfort limits.",
  equipment: "Maintain room-level HVAC, lighting, computer, and equipment ratings.",
  timetable: "Plan room allocation and compare estimated and observed occupancy.",
  analytics: "Explore source-labelled readings and compare load by location and period.",
  twin: "Inspect room telemetry and thermal simulation output by space and hour.",
  hvac: "Project room schedules with occupancy, weather, capacity, and comfort constraints.",
  scenarios: "Run a building-level thermal scenario with the existing trained model.",
  anomalies: "Review unusual loads, after-hours cooling, and thermal comfort events.",
  datasets: "Download input templates and review the supported datasets.",
  training: "Train the thermal twin or evaluate ASHRAE meter forecasts.",
  performance: "Review chronological holdout metrics and synthetic anomaly evaluation.",
  recommendations: "Review simulated room schedules before approving operating changes.",
  notifications: "Follow operating schedules, energy alerts, and model updates.",
  reports: "Download source-labelled performance and sustainability reports.",
  users: "Manage administrator, facility manager, and viewer access.",
  settings: "Configure your campus location, time zone, and reporting currency."
};

type WorkspaceData = { campus: Campus | undefined; campusId: string; campuses: Campus[]; buildings: Building[]; floors: Floor[]; rooms: Room[];
  admin: boolean; manager: boolean; version: number; selectCampus: (id: string) => void; refresh: () => void;
  notify: (text: string, error?: boolean) => void };
const Context = createContext<WorkspaceData | null>(null);
export function useWorkspace() {
  const value = useContext(Context);
  if (!value) throw new Error("Campus workspace is unavailable");
  return value;
}

export default function Workspace({ children }: { children: ReactNode }) {
  const path = usePathname();
  const section = path.split("/")[2] ?? "";
  const activeGroup = groups.find(group => group.items.some(item => item.key === section));
  const active = activeGroup?.items.find(item => item.key === section);
  const [collapsed, setCollapsed] = useState(false);
  const [mobile, setMobile] = useState(false);
  const [selection, setSelection] = useState("");
  const [version, setVersion] = useState(0);
  const [message, setMessage] = useState<{ text: string; error?: boolean } | null>(null);
  const session = useQuery<CurrentUser>("auth/me");
  const campuses = useQuery<Campus[]>(session.data ? "assets/campuses" : null, version);
  const buildings = useQuery<Building[]>(session.data ? "buildings" : null, version);
  const floors = useQuery<Floor[]>(session.data ? "assets/floors" : null, version);
  const rooms = useQuery<Room[]>(session.data ? "assets/rooms" : null, version);
  const campus = campuses.data?.find(item => item.id === selection) ?? campuses.data?.[0];
  const admin = session.data?.roles.includes("administrator") ?? false;
  const manager = admin || (session.data?.roles.includes("facility_manager") ?? false);
  useEffect(() => {
    const saved = localStorage.getItem("wattwise-campus");
    if (saved) setSelection(saved);
    setCollapsed(localStorage.getItem("wattwise-nav-collapsed") === "true");
  }, []);
  useEffect(() => {
    if (!message) return;
    const timer = window.setTimeout(() => setMessage(null), message.error ? 9000 : 4500);
    return () => window.clearTimeout(timer);
  }, [message]);
  function selectCampus(id: string) { setSelection(id); localStorage.setItem("wattwise-campus", id); }
  function refresh() { setVersion(value => value + 1); }
  async function loadDemo() {
    try {
      const result = await send<{ campusId: string }>("energy/demo", "POST");
      selectCampus(result.campusId); refresh(); setMessage({ text: "Synthetic campus loaded." });
    } catch (error) { setMessage({ text: (error as Error).message, error: true }); }
  }
  async function logout() {
    await fetch("/api/auth/logout", { method: "POST" });
    window.location.assign("/login");
  }
  const [demoBusy, setDemoBusy] = useState(false);
  const state = { campus, campusId: campus?.id ?? "", campuses: campuses.data ?? [], buildings: buildings.data ?? [],
    floors: floors.data ?? [], rooms: rooms.data ?? [], admin, manager, version, selectCampus, refresh,
    notify: (text: string, error = false) => setMessage({ text, error }) };
  return <Context.Provider value={state}><div className={`ww-shell ${collapsed ? "ww-collapsed" : ""}`}>
    <a className="ww-skip" href="#workspace-main">Skip to content</a>
    {mobile && <button className="ww-scrim" aria-label="Close navigation" onClick={() => setMobile(false)}/>}
    <aside className={`ww-sidebar ${mobile ? "ww-mobile-open" : ""}`}>
      <Link href="/dashboard" className="ww-brand" onClick={() => setMobile(false)}><span className="ww-brand-icon"><Zap size={20} fill="currentColor"/></span><span className="ww-nav-text">WattWise</span></Link>
      <nav aria-label="Workspace">{groups.filter(group => !group.admin || admin).map(group => <div className="ww-nav-group" key={group.title}>
        <p className="ww-nav-heading">{group.title}</p>
        {group.items.filter(item => !("admin" in item && item.admin) || admin).map(({ key, title, icon: Icon }) =>
          <Link key={key} href={key ? `/dashboard/${key}` : "/dashboard"} title={title} aria-label={title} className={section === key ? "ww-nav-active" : ""} aria-current={section === key ? "page" : undefined} onClick={() => setMobile(false)}>
            <Icon size={17} strokeWidth={1.7}/><span className="ww-nav-text">{title}</span>
          </Link>)}
      </div>)}</nav>
      <button className="ww-collapse-button" aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"} onClick={() => {
        setCollapsed(!collapsed); localStorage.setItem("wattwise-nav-collapsed", String(!collapsed));
      }}><PanelLeftClose size={17}/><span className="ww-nav-text">Collapse sidebar</span></button>
    </aside>
    <div className="ww-main">
      <header className="ww-top"><div className="flex min-w-0 items-center gap-3"><Button className="ww-menu" variant="ghost" size="icon" aria-label="Open navigation" onClick={() => setMobile(true)}><Menu size={20}/></Button>
        <div className="ww-crumb"><span>{activeGroup?.title ?? "Workspace"}</span><ChevronRight size={14}/><strong>{active?.title ?? "Page"}</strong></div>
      </div><div className="flex items-center gap-2 sm:gap-3">
        {campuses.data?.length ? <select className="ww-input ww-campus-select" aria-label="Active campus" value={state.campusId} onChange={event => selectCampus(event.target.value)}>
          {campuses.data.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
        </select> : null}
        <Button asChild variant="ghost" size="icon"><Link href="/dashboard/notifications" aria-label="Notifications"><Bell size={19}/></Link></Button>
        <div className="ww-avatar" title={session.data?.displayName}>{session.data?.displayName?.split(" ").slice(0, 2).map(word => word[0]).join("").toUpperCase() || "WW"}</div>
        <Button variant="ghost" size="icon" aria-label="Sign out" title="Sign out" onClick={logout}><LogOut size={17}/></Button>
      </div></header>
      <main className="ww-content" id="workspace-main">
        <div className="ww-page-head"><div><h1>{active?.title ?? "Campus workspace"}</h1><p>{descriptions[section]}</p></div>
          {admin && (!campus || section === "settings") && <Button disabled={demoBusy} variant="outline" onClick={async () => { setDemoBusy(true); await loadDemo(); setDemoBusy(false); }}>
            <Database size={16}/>{demoBusy ? "Loading campus…" : "Load demo campus"}
          </Button>}
        </div>
        <Feedback loading={session.loading || campuses.loading || buildings.loading || floors.loading || rooms.loading}
          error={session.error ?? campuses.error ?? buildings.error ?? floors.error ?? rooms.error}
          empty={((activeGroup?.admin || (active && "admin" in active && active.admin)) && !admin) ? "Administrator access is required." : undefined}>
          {children}
        </Feedback>
      </main>
    </div>
    <Toast message={message}/>
  </div></Context.Provider>;
}
