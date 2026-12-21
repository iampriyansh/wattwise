import { NextRequest, NextResponse } from "next/server";

export function middleware(request: NextRequest) {
  if (request.nextUrl.pathname.startsWith("/dashboard") && !request.cookies.has("wattwise_session"))
    return NextResponse.redirect(new URL("/login", request.url));
  if (request.nextUrl.pathname === "/login" && request.cookies.has("wattwise_session"))
    return NextResponse.redirect(new URL("/dashboard", request.url));
  return NextResponse.next();
}
export const config = { matcher: ["/dashboard/:path*", "/login"] };
