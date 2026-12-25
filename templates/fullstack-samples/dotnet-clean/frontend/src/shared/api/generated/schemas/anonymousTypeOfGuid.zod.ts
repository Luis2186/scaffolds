import * as zod from 'zod';

export const AnonymousTypeOfGuid = zod.object({
  "id": zod.uuid()
})

export type AnonymousTypeOfGuid = zod.input<typeof AnonymousTypeOfGuid>;
export type AnonymousTypeOfGuidOutput = zod.output<typeof AnonymousTypeOfGuid>;
