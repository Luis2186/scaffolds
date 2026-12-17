import { rmSync } from 'node:fs';

// A problem that the person can solve: only its message is shown.
export class UserError extends Error {}

// Never hides the result of the creation: antivirus programs can hold a file for a moment.
export function remove(folder) {
  try {
    rmSync(folder, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  } catch (error) {
    console.error(`Could not delete ${folder}: ${error.message}`);
  }
}
