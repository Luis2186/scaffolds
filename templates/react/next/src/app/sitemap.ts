import type { MetadataRoute } from "next";
import { site } from "../shared/lib/site";

// Every public page, so that search engines find them. Add each new one here.
export default function sitemap(): MetadataRoute.Sitemap {
  return [{ url: new URL("/", site.url).href, changeFrequency: "weekly", priority: 1 }];
}
