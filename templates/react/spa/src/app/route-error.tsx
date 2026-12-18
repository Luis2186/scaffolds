import { useEffect } from "react";
import { isRouteErrorResponse, Link, useRouteError } from "react-router";

// Shown instead of a page that failed. The details go to the console, never to the person.
export function RouteError() {
  const error = useRouteError();
  useEffect(() => {
    console.error(error);
  }, [error]);
  const title = isRouteErrorResponse(error) ? `${String(error.status)} ${error.statusText}` : "Something went wrong";

  return (
    <main className="mx-auto max-w-5xl px-6 py-10">
      <h1 className="text-2xl font-semibold">{title}</h1>
      <p className="mt-2 text-muted">Try again in a moment.</p>
      <Link to="/" className="mt-6 inline-block text-accent underline">
        Go to the home page
      </Link>
    </main>
  );
}
