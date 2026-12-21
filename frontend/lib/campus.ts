export type Campus = { id: string; name: string; timeZone: string; latitude: number; longitude: number; currency: string; synthetic: boolean; weatherEnabled: boolean };
export type Building = { id: string; campusId: string; campus: string; name: string; code: string; floorAreaM2: number; occupancyCapacity: number; openHour: number; closeHour: number; hvacCapacityKwh: number; tariffPerKwh: number; carbonKgPerKwh: number };
export type Floor = { id: string; buildingId: string; level: number; name: string };
export type Room = { id: string; floorId: string; number: string; name: string; type: string; capacity: number; areaM2: number; openHour: number; closeHour: number; minComfortC: number; maxComfortC: number };
export type Equipment = { id: string; roomId: string; name: string; category: string; quantity: number; ratedKw: number };
export type Slot = { id: string; roomId: string; kind: string; weekday: number; date: string | null; subject: string; faculty: string; startMinute: number; endMinute: number; occupants: number };
export type Occupancy = { hour: string; scheduled: number; measured: number | null; override: number | null; synthetic: number | null; effective: number; source: string };
export type Reading = { id: string; roomId: string; hour: string; source: string; hvacKwh: number; lightingKwh: number; equipmentKwh: number; indoorC: number | null };
export type Recommendation = { id: string; roomId: string; date: string; status: string; weatherSource: string; baselineKwh: number; optimizedKwh: number; comfortableHours: number; occupiedHours: number; resultJson: string };
export type Projection = { hour: string; occupants: number; occupancySource: string; indoorC: number; energyKwh: number; hvacKwh: number; lightingKwh: number; equipmentKwh: number; setpointC: number | null; lightingRecommended: boolean; comfortViolationC: number };
export type Simulation = { model: string; source: string; warning: string | null; optimized: { hours: Projection[] }; baseline: { hours: Projection[] } };
export type Alert = { id: string; roomId: string; hour: string; source: string; kind: string; severity: string; evidence: string; action: string };
export type Total = { kwh: number; hvacKwh: number; lightingKwh: number; equipmentKwh: number; cost: number; carbonKg: number; readingCount: number };
export type EnergyGroup = { key: string; name: string; energy: Total };
export type Cell = { roomId: string; room: string; hour: string; occupants: number; source: string };
export type Demand = { hour: string; occupants: number; scheduled: number; predictedKwh: number | null; forecastRooms: number };
export type Summary = { source: string; currency: string; timeZone: string; total: Total; buildings: EnergyGroup[]; floors: EnergyGroup[]; rooms: EnergyGroup[]; daily: EnergyGroup[]; monthly: EnergyGroup[]; forecast: Demand[]; forecastDate: string; predictedDailyKwh: number | null; savingsKwh: number; savingsCost: number; savingsCarbonKg: number; comfortableHours: number; occupiedHours: number; alerts: Alert[]; recommendations: Recommendation[]; occupancy: Cell[] };
export type CurrentUser = { displayName: string; email: string; roles: string[] };

export const proxy = "/api/backend/api/";
export async function request<T>(route: string, options: RequestInit = {}): Promise<T> {
  const headers = new Headers(options.headers);
  if (typeof options.body === "string") headers.set("content-type", "application/json");
  const response = await fetch(proxy + route, { ...options, headers, cache: "no-store" });
  const raw = await response.text();
  const body = raw && response.headers.get("content-type")?.includes("json") ? JSON.parse(raw) : null;
  if (!response.ok) {
    const values = body?.errors ? Object.values(body.errors).flat().filter(item => typeof item === "string") : [];
    throw new Error(values.join(" ") || body?.error || body?.detail || body?.title || (response.status === 401 ? "Your session has expired. Sign in again." : "The request failed."));
  }
  return body as T;
}
export function send<T>(route: string, method: string, body?: unknown) {
  return request<T>(route, { method, body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body) });
}
export const number = (value: number, digits = 1) => new Intl.NumberFormat("en", { maximumFractionDigits: digits }).format(value);
export const unit = (value: number, label: string) => `${number(value)} ${label}`;
export const dateAt = (zone = "UTC", dayOffset = 0) => {
  const parts = new Intl.DateTimeFormat("en-CA", { timeZone: zone, year: "numeric", month: "2-digit", day: "2-digit" }).formatToParts();
  const component = (name: string) => Number(parts.find(part => part.type === name)?.value);
  return new Date(Date.UTC(component("year"), component("month") - 1, component("day") + dayOffset)).toISOString().slice(0, 10);
};
export const time = (value: string, timeZone = "UTC") => new Intl.DateTimeFormat("en-GB", { hour: "2-digit", minute: "2-digit", timeZone }).format(new Date(value));
export const projected = (item: Recommendation): Simulation => JSON.parse(item.resultJson) as Simulation;
export const buildingName = (location: Building) => `${location.name} - ${location.campus}`;
