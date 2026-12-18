import { site } from "../../shared/lib/site";

export function HomeIntro() {
  return (
    <section>
      <h1 className="text-3xl font-semibold">{site.name}</h1>
      <p className="mt-2 text-muted">Add each feature in its own folder under src/features. AGENTS.md explains how.</p>
    </section>
  );
}
