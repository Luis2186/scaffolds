import { z } from "zod";

const failedRequest = z.object({ status: z.number(), info: z.unknown().optional() });

const wrongField = z.object({ code: z.string(), description: z.string(), property: z.string() });

const problem = z.object({
  code: z.string().optional(),
  title: z.string().nullish(),
  detail: z.string().nullish(),
  // Which fields of the request are wrong, in a 400.
  errors: z.array(wrongField).optional(),
});

export type Problem = z.infer<typeof problem> & { status: number };

// What the API answered when it refused a request (Problem Details), from the error that the generated client throws.
// Decide by `status` or `code`, never by the text. Undefined when the error is something else, such as no connection.
export function problemOf(error: unknown): Problem | undefined {
  const request = failedRequest.safeParse(error);
  if (!request.success) return undefined;

  const { status, info } = request.data;
  const answer = problem.safeParse(info);
  return answer.success ? { ...answer.data, status } : { status };
}
