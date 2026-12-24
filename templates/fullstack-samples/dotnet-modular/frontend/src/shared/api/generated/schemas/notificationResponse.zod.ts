import * as zod from 'zod';

export const NotificationResponse = zod.object({
  "id": zod.uuid(),
  "orderId": zod.uuid(),
  "message": zod.string(),
  "createdAt": zod.iso.datetime({"offset":true})
})

export type NotificationResponse = zod.input<typeof NotificationResponse>;
export type NotificationResponseOutput = zod.output<typeof NotificationResponse>;
