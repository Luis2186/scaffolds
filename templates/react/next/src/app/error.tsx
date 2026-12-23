"use client";

import { useEffect } from "react";

// Shown instead of a page that failed. The details go to the console, never to the person.
export default function PageError({ error, retry }: { error: Error & { digest?: string }; retry: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <section>
      <h1 className="text-2xl font-semibold">Something went wrong</h1>
      <button type="button" onClick={retry} className="mt-6 text-accent underline">
        Try again
      </button>
    </section>
  );
}
