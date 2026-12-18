import { Link } from "react-router";

export function NotFoundPage() {
  return (
    <section>
      <h1 className="text-3xl font-semibold">Page not found</h1>
      <p className="mt-2 text-muted">The address may be wrong, or the page may have moved.</p>
      <Link to="/" className="mt-6 inline-block text-accent underline">
        Go to the home page
      </Link>
    </section>
  );
}
