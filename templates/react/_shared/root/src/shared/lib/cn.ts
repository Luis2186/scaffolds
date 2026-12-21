import { clsx, type ClassValue } from "clsx";
import { twMerge } from "tailwind-merge";

// Joins class names, and when two Tailwind classes set the same thing, the last one wins.
export function cn(...classes: ClassValue[]) {
  const joined = clsx(classes);
  return twMerge(joined);
}
