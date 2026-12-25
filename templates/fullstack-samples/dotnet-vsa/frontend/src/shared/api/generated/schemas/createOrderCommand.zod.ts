import * as zod from 'zod';

export const CreateOrderCommand = zod.object({
  "customerName": zod.string()
})

export type CreateOrderCommand = zod.input<typeof CreateOrderCommand>;
export type CreateOrderCommandOutput = zod.output<typeof CreateOrderCommand>;
