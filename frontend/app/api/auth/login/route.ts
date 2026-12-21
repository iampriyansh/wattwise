import { NextRequest, NextResponse } from "next/server";

const api = process.env.WATTWISE_API_URL ?? "http://localhost:8080";
const secureCookie = process.env.WATTWISE_COOKIE_SECURE === undefined ? process.env.NODE_ENV === "production" : process.env.WATTWISE_COOKIE_SECURE === "true";
export async function POST(request: NextRequest) {
  try {
    const credentials = await request.json();
    const response = await fetch(`${api}/api/auth/login`, { method: "POST", headers: { "content-type": "application/json" }, body: JSON.stringify(credentials), cache: "no-store" });
    const body = await response.json();
    if (!response.ok) return NextResponse.json(body, { status: response.status });
    const result = NextResponse.json({ expiresAtUtc: body.expiresAtUtc });
    result.cookies.set("wattwise_session", body.accessToken, { httpOnly: true, secure: secureCookie, sameSite: "lax", path: "/", expires: new Date(body.expiresAtUtc) });
    return result;
  } catch { return NextResponse.json({ error: "Authentication service is unavailable." }, { status: 503 }); }
}
