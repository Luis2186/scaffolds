import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = { title: "Page not found" };

export default function NotFound() {
  return (
    <section>
      <h1 className="text-3xl font-semibold">Page not found</h1>
      <p className="mt-2 text-muted">The address may be wrong, or the page may have moved.</p>
      <Link href="/" className="mt-6 inline-block text-accent underline">
        Go to the home page
      </Link>
    </section>
  );
}
