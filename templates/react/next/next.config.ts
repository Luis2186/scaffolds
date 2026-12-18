import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // A self-contained server in .next/standalone, which is all the container needs.
  output: "standalone",
  // The React Compiler memoizes components and hooks, so the code does not need useMemo or useCallback.
  reactCompiler: true,
  typedRoutes: true,
  poweredByHeader: false,
  // The headers of every response. The Content-Security-Policy is not here: src/proxy.ts sends it, with a new nonce each time.
  headers() {
    return Promise.resolve([
      {
        source: "/:path*",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
          { key: "Strict-Transport-Security", value: "max-age=31536000" },
        ],
      },
    ]);
  },
};

export default nextConfig;
