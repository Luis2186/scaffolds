import { NextResponse, type NextRequest } from "next/server";

// Every page gets a Content-Security-Policy with a new nonce. Next.js reads the nonce from the request
// and puts it on its own scripts, so no other script can run. Pages are then rendered on each request.
export function contentSecurityPolicy(nonce: string, development = process.env.NODE_ENV === "development") {
  return [
    "default-src 'self'",
    // In development React needs eval to rebuild the call stacks of errors.
    `script-src 'self' 'nonce-${nonce}' 'strict-dynamic'${development ? " 'unsafe-eval'" : ""}`,
    `style-src 'self'${development ? " 'unsafe-inline'" : ""}`,
    // next/image and the style prop send style attributes, which cannot carry a nonce. This allows only
    // attributes: a style element or a stylesheet from elsewhere is still blocked.
    "style-src-attr 'unsafe-inline'",
    "img-src 'self' data: blob:",
    "font-src 'self'",
    // Add the origin of your API here when the browser calls one.
    "connect-src 'self'",
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
    // No upgrade-insecure-requests: it breaks a site reached over plain HTTP, such as an internal address,
    // and the Strict-Transport-Security header of next.config.ts already keeps browsers on HTTPS.
  ].join("; ");
}

export function proxy(request: NextRequest) {
  const id = crypto.randomUUID();
  const nonce = Buffer.from(id).toString("base64");
  const policy = contentSecurityPolicy(nonce);

  const headers = new Headers(request.headers);
  headers.set("x-nonce", nonce);
  headers.set("Content-Security-Policy", policy);

  const response = NextResponse.next({ request: { headers } });
  response.headers.set("Content-Security-Policy", policy);
  return response;
}

export const config = {
  matcher: [
    // Pages only: not the API, the static files, the image optimizer or the prefetches, which need no policy.
    {
      source: "/((?!api/|api$|_next/static|_next/image|favicon.ico$|icon.svg$|robots.txt$|sitemap.xml$).*)",
      missing: [
        { type: "header", key: "next-router-prefetch" },
        { type: "header", key: "purpose", value: "prefetch" },
      ],
    },
  ],
};
