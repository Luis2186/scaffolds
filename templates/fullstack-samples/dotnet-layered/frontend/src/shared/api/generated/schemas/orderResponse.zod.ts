import * as zod from 'zod';

export const OrderResponse = zod.object({
  "id": zod.uuid(),
  "customerName": zod.string(),
  "status": zod.enum(['Pending', 'Shipped', 'Cancelled']),
  "createdAt": zod.iso.datetime({"offset":true})
})

export type OrderResponse = zod.input<typeof OrderResponse>;
export type OrderResponseOutput = zod.output<typeof OrderResponse>;
