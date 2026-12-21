"use client";
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
type Row = { name: string; baseline: number; optimized: number };
export function Analytics({ rows }: { rows: Row[] }) {
  return <div className="h-72 w-full"><ResponsiveContainer width="100%" height="100%"><BarChart data={rows} margin={{ left: -20, right: 12, top: 10 }}><CartesianGrid stroke="#e8eeea" vertical={false}/><XAxis dataKey="name" tickLine={false} axisLine={false}/><YAxis tickLine={false} axisLine={false}/><Tooltip/><Bar dataKey="baseline" name="Baseline kWh" fill="#a9b8af" radius={[6,6,0,0]}/><Bar dataKey="optimized" name="Optimized kWh" fill="#168364" radius={[6,6,0,0]}/></BarChart></ResponsiveContainer></div>;
}
