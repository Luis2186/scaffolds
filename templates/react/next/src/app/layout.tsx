import type { Metadata } from "next";
import type { ReactNode } from "react";
import Link from "next/link";
import { connection } from "next/server";
import { site } from "../shared/lib/site";
import { Providers } from "./providers";
import "../styles.css";

export const metadata: Metadata = {
  metadataBase: site.url,
  title: { default: site.name, template: `%s | ${site.name}` },
  description: site.description,
};

export default async function RootLayout({ children }: { children: ReactNode }) {
  // The nonce of the Content-Security-Policy is new on each request (src/proxy.ts), and Next.js can only
  // put it on its scripts while rendering, so pages are rendered on each request and never prebuilt.
  await connection();

  return (
    <html lang="en">
      <body className="min-h-dvh bg-surface text-ink antialiased">
        <Providers>
          <header className="border-b border-line">
            <nav aria-label="Main" className="mx-auto flex max-w-5xl items-center gap-6 px-6 py-4">
              <Link href="/" className="font-semibold">
                {site.name}
              </Link>
            </nav>
          </header>
          <main className="mx-auto max-w-5xl px-6 py-10">{children}</main>
        </Providers>
      </body>
    </html>
  );
}
