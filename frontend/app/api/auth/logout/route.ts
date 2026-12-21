import { NextResponse } from "next/server";
const secureCookie = process.env.WATTWISE_COOKIE_SECURE === undefined ? process.env.NODE_ENV === "production" : process.env.WATTWISE_COOKIE_SECURE === "true";
export async function POST() { const response = NextResponse.json({ ok: true }); response.cookies.set("wattwise_session", "", { httpOnly: true, secure: secureCookie, sameSite: "lax", path: "/", maxAge: 0 }); return response; }
