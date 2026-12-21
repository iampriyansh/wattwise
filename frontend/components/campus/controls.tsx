"use client";

import { AlertCircle, ArrowDownToLine, Check, ChevronLeft, ChevronRight, LoaderCircle, Search } from "lucide-react";
import { type ReactNode, useEffect, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { request } from "@/lib/campus";

export function useQuery<T>(path: string | null, version = 0) {
  const [state, setState] = useState<{ key: string; path: string | null; data?: T; error?: string }>({ key: "", path: null });
  const key = path === null ? "" : `${version}:${path}`;
  useEffect(() => {
    if (!path) return;
    const controller = new AbortController();
    request<T>(path, { signal: controller.signal }).then(data => {
      if (!controller.signal.aborted) setState({ key, path, data });
    }).catch(error => {
      if (!controller.signal.aborted) setState({ key, path, error: error.message });
    });
    return () => controller.abort();
  }, [key, path]);
  return { data: state.path === path ? state.data : undefined, error: state.key === key ? state.error : undefined,
    loading: Boolean(path && state.key !== key && (state.path !== path || state.data === undefined)) };
}

export function Panel({ title, description, action, children, className = "" }: { title: string; description?: string; action?: ReactNode; children: ReactNode; className?: string }) {
  return <Card className={`ww-panel ${className}`}><div className="ww-panel-head"><div><h2>{title}</h2>{description && <p>{description}</p>}</div>{action}</div>{children}</Card>;
}

export function Feedback({ loading, error, empty, children }: { loading?: boolean; error?: string; empty?: string; children?: ReactNode }) {
  if (loading) return <div role="status" className="space-y-3 p-5"><span className="sr-only">Loading</span>{[1, 2, 3].map(item => <div key={item} className="h-8 animate-pulse rounded bg-slate-100"/>)}</div>;
  if (error) return <div role="alert" className="ww-feedback"><AlertCircle size={17}/>{error}</div>;
  if (empty) return <div className="ww-empty">{empty}</div>;
  return <>{children}</>;
}

export function Toast({ message }: { message: { text: string; error?: boolean } | null }) {
  return message && <div className={`ww-toast ${message.error ? "ww-toast-error" : ""}`} role={message.error ? "alert" : "status"}>
    {message.error ? <AlertCircle size={17}/> : <Check size={17}/>} {message.text}
  </div>;
}

export function Download({ href, children }: { href: string; children: ReactNode }) {
  return <Button asChild variant="outline" size="sm"><a href={href}><ArrowDownToLine size={15}/>{children}</a></Button>;
}

export function Busy({ busy, children }: { busy: boolean; children: ReactNode }) {
  return <Button disabled={busy}>{busy && <LoaderCircle size={15} className="animate-spin"/>}{children}</Button>;
}

export function Table<T>({ rows, columns, rowKey, search }: { rows: T[]; columns: { title: string; render: (row: T) => ReactNode }[];
  rowKey: (row: T) => string; search?: (row: T) => string }) {
  const [filter, setFilter] = useState("");
  const [page, setPage] = useState(0);
  const filtered = search && filter ? rows.filter(row => search(row).toLowerCase().includes(filter.toLowerCase())) : rows;
  const pageSize = 10;
  const total = Math.max(1, Math.ceil(filtered.length / pageSize));
  const index = Math.min(page, total - 1);
  return <>
    {search && <label className="ww-search"><Search size={16}/><input placeholder="Search records" aria-label="Search records" value={filter} onChange={event => { setFilter(event.target.value); setPage(0); }}/></label>}
    {!filtered.length ? <Feedback empty="No records match the current view."/> : <div className="overflow-x-auto"><table className="ww-table">
      <thead><tr>{columns.map(column => <th scope="col" key={column.title}>{column.title}</th>)}</tr></thead>
      <tbody>{filtered.slice(index * pageSize, (index + 1) * pageSize).map(row => <tr key={rowKey(row)}>{columns.map(column => <td key={column.title}>{column.render(row)}</td>)}</tr>)}</tbody>
    </table></div>}
    {total > 1 && <div className="ww-pager"><span>Page {index + 1} of {total}</span>
      <Button type="button" variant="outline" size="sm" aria-label="Previous page" disabled={index === 0} onClick={() => setPage(index - 1)}><ChevronLeft size={16}/></Button>
      <Button type="button" variant="outline" size="sm" aria-label="Next page" disabled={index + 1 === total} onClick={() => setPage(index + 1)}><ChevronRight size={16}/></Button>
    </div>}
  </>;
}

export function Confirm({ title, detail, busy, onConfirm, onClose }: { title: string; detail: string; busy: boolean; onConfirm: () => void; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  useEffect(() => { dialog.current?.showModal(); }, []);
  return <dialog className="ww-dialog" ref={dialog} onCancel={onClose} aria-labelledby="confirm-title">
    <h2 id="confirm-title">{title}</h2><p>{detail}</p><div className="mt-5 flex justify-end gap-2">
      <Button type="button" variant="outline" onClick={onClose} disabled={busy}>Cancel</Button>
      <Button type="button" onClick={onConfirm} disabled={busy}>Delete record</Button>
    </div>
  </dialog>;
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return <label className="ww-field"><span>{label}</span>{children}</label>;
}
export const field = "ww-input";

export function Badge({ children, tone = "" }: { children: ReactNode; tone?: string }) {
  return <span className={`ww-badge ${tone ? `ww-badge-${tone}` : ""}`}>{children}</span>;
}
