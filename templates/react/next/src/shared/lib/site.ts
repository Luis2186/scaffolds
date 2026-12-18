import { z } from "zod";

// NEXT_PUBLIC_SITE_URL is the public address of the site. Links in the sitemap and in shared pages use it.
// It is read when the site is built, so set it in the build of each environment.
const env = z
  .object({ NEXT_PUBLIC_SITE_URL: z.url().default("http://localhost:3000") })
  .parse({ NEXT_PUBLIC_SITE_URL: process.env.NEXT_PUBLIC_SITE_URL });

export const site = {
  name: "app-template",
  description: "app-template",
  url: new URL(env.NEXT_PUBLIC_SITE_URL),
};
