import * as zod from 'zod';

export const CreateOrderBody = zod.object({
  "customerName": zod.string()
})

export type CreateOrderBody = zod.input<typeof CreateOrderBody>;
export type CreateOrderBodyOutput = zod.output<typeof CreateOrderBody>;
