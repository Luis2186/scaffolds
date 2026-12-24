import * as zod from 'zod';

export const ProblemDetails = zod.object({
  "type": zod.string().nullish(),
  "title": zod.string().nullish(),
  "status": zod.int().nullish(),
  "detail": zod.string().nullish(),
  "instance": zod.string().nullish()
})

export type ProblemDetails = zod.input<typeof ProblemDetails>;
export type ProblemDetailsOutput = zod.output<typeof ProblemDetails>;
