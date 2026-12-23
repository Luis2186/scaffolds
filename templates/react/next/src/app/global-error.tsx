"use client";

import { useEffect } from "react";

// Replaces the whole document when the root layout itself fails, so it brings its own html and body.
export default function GlobalError({ error, retry }: { error: Error & { digest?: string }; retry: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <html lang="en">
      <body>
        <h1>Something went wrong</h1>
        <button type="button" onClick={retry}>
          Try again
        </button>
      </body>
    </html>
  );
}
