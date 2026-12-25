import * as zod from 'zod';

export const OrderStatus = zod.enum(['Pending', 'Shipped', 'Cancelled'])

export type OrderStatus = zod.input<typeof OrderStatus>;
export type OrderStatusOutput = zod.output<typeof OrderStatus>;
