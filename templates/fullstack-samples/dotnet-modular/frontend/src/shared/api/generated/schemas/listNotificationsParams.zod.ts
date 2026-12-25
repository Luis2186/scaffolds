import * as zod from 'zod';

export const ListNotificationsParams = zod.object({
  "orderId": zod.uuid()
})

export type ListNotificationsParams = zod.input<typeof ListNotificationsParams>;
export type ListNotificationsParamsOutput = zod.output<typeof ListNotificationsParams>;
