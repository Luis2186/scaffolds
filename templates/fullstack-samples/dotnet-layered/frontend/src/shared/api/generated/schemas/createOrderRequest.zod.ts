import * as zod from 'zod';

export const CreateOrderRequest = zod.object({
  "customerName": zod.string()
})

export type CreateOrderRequest = zod.input<typeof CreateOrderRequest>;
export type CreateOrderRequestOutput = zod.output<typeof CreateOrderRequest>;
