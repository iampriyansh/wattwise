import { cookies } from "next/headers";
import { NextRequest, NextResponse } from "next/server";

const api = process.env.WATTWISE_API_URL ?? "http://localhost:8080";
async function forward(request: NextRequest) {
  const token = (await cookies()).get("wattwise_session")?.value;
  if (!token) return NextResponse.json({ error: "Authentication required." }, { status: 401 });
  const target = `${api.replace(/\/$/, "")}/${request.nextUrl.pathname.replace(/^\/api\/backend\//, "")}${request.nextUrl.search}`;
  const headers = new Headers({ authorization: `Bearer ${token}` });
  const contentType = request.headers.get("content-type"); if (contentType) headers.set("content-type", contentType);
  const body = ["GET", "HEAD"].includes(request.method) ? undefined : await request.arrayBuffer();
  try {
    const upstream = await fetch(target, { method: request.method, headers, body, cache: "no-store" });
    const payload = await upstream.arrayBuffer();
    const responseHeaders = new Headers({ "content-type": upstream.headers.get("content-type") ?? "application/json" });
    const disposition = upstream.headers.get("content-disposition"); if (disposition) responseHeaders.set("content-disposition", disposition);
    return new NextResponse([204, 205, 304].includes(upstream.status) ? null : payload, { status: upstream.status, headers: responseHeaders });
  } catch { return NextResponse.json({ error: "WattWise API is unavailable." }, { status: 503 }); }
}
export { forward as GET, forward as POST, forward as PATCH, forward as PUT, forward as DELETE };
