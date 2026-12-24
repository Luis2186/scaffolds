import {
  z as zod
} from 'zod';

import {
  AnonymousTypeOfGuid,
  NotificationResponse,
  OrderResponse
} from './schemas';
import type {
  AnonymousTypeOfGuidOutput,
  CreateOrderCommand,
  ListNotificationsParams,
  NotificationResponseOutput,
  OrderResponseOutput
} from './schemas';

const getHeaders = (...sources: (RequestInit['headers'] | Record<string, string | number | boolean | bigint | readonly string[] | undefined>)[]) => {
  const seen = new Set<string>();
  const layers: [string, string | readonly string[]][][] = [];
  for (const source of sources.reverse()) {
    if (!source) continue;
    const entries = source instanceof Headers
      ? source.entries()
      : Symbol.iterator in source
        ? Array.from(source as Iterable<Iterable<string>>, (entry) => Array.from(entry) as [string, string])
        : Object.entries<string | number | boolean | bigint | readonly string[] | undefined>(source);
    const layer: [string, string | readonly string[]][] = [];
    for (const [name, value] of entries) {
      if (value !== undefined && !seen.has(name.toLowerCase())) layer.push([name, typeof value === 'object' ? value : String(value)]);
    }
    for (const [name] of layer) seen.add(name.toLowerCase());
    layers.push(layer);
  }
  return Object.fromEntries(layers.reverse().flat()) as Extract<RequestInit['headers'], Record<string, unknown>>;
};

export const getListNotificationsUrl = (params: ListNotificationsParams,) => {
  const normalizedParams = new URLSearchParams();

  Object.entries(params || {}).forEach(([key, value]) => {

    if (value !== undefined) {
      normalizedParams.append(key, value === null ? 'null' : String(value))
    }
  });

  const stringifiedParams = normalizedParams.toString();

  return stringifiedParams.length > 0 ? `/api/v1/notifications?${stringifiedParams}` : `/api/v1/notifications`
}

export const listNotifications = async (params: ListNotificationsParams, options?: RequestInit): Promise<NotificationResponseOutput[]> => {

  const res = await fetch(getListNotificationsUrl(params),
  {
    ...options,
    method: 'GET'


  }
)

  const contentType = (res.headers.get('content-type') ?? '').toLowerCase();
  const body = [204, 205, 304].includes(res.status) ? null : await res.text();
  if (!res.ok) {

    const err: globalThis.Error & {info?: any, status?: number} = new globalThis.Error();
    err.status = res.status;
    try {
      err.info = body ? JSON.parse(body) : {};
    } catch (cause) {
      Object.defineProperty(err, 'cause', { value: cause, configurable: true, writable: true });
    }
    throw err;
  }
  const parsedBody = body ? (contentType.includes('json') ? JSON.parse(body) : body) : {}
  const data = res.ok && contentType.includes('json') ? zod.array(NotificationResponse).parse(parsedBody) : parsedBody
  return data
}



export const getCreateOrderUrl = () => {




  return `/api/v1/orders`
}

export const createOrder = async (createOrderCommand: CreateOrderCommand, options?: RequestInit): Promise<AnonymousTypeOfGuidOutput> => {

  const res = await fetch(getCreateOrderUrl(),
  {
    ...options,
    method: 'POST',
    headers: getHeaders({ 'Content-Type': 'application/json' }, options?.headers),
    body: JSON.stringify(createOrderCommand)
  }
)

  const contentType = (res.headers.get('content-type') ?? '').toLowerCase();
  const body = [204, 205, 304].includes(res.status) ? null : await res.text();
  if (!res.ok) {

    const err: globalThis.Error & {info?: AnonymousTypeOfGuid, status?: number} = new globalThis.Error();
    err.status = res.status;
    try {
      err.info = body ? JSON.parse(body) : {};
    } catch (cause) {
      Object.defineProperty(err, 'cause', { value: cause, configurable: true, writable: true });
    }
    throw err;
  }
  const parsedBody = body ? (contentType.includes('json') ? JSON.parse(body) : body) : {}
  const data = res.ok && contentType.includes('json') ? AnonymousTypeOfGuid.parse(parsedBody) : parsedBody
  return data
}



export const getGetOrderUrl = (id: string,) => {




  return `/api/v1/orders/${encodeURIComponent(String(id))}`
}

export const getOrder = async (id: string, options?: RequestInit): Promise<OrderResponseOutput> => {

  const res = await fetch(getGetOrderUrl(id),
  {
    ...options,
    method: 'GET'


  }
)

  const contentType = (res.headers.get('content-type') ?? '').toLowerCase();
  const body = [204, 205, 304].includes(res.status) ? null : await res.text();
  if (!res.ok) {

    const err: globalThis.Error & {info?: OrderResponse, status?: number} = new globalThis.Error();
    err.status = res.status;
    try {
      err.info = body ? JSON.parse(body) : {};
    } catch (cause) {
      Object.defineProperty(err, 'cause', { value: cause, configurable: true, writable: true });
    }
    throw err;
  }
  const parsedBody = body ? (contentType.includes('json') ? JSON.parse(body) : body) : {}
  const data = res.ok && contentType.includes('json') ? OrderResponse.parse(parsedBody) : parsedBody
  return data
}



export const getCancelOrderUrl = (id: string,) => {




  return `/api/v1/orders/${encodeURIComponent(String(id))}/cancel`
}

export const cancelOrder = async (id: string, options?: RequestInit): Promise<void> => {

  const res = await fetch(getCancelOrderUrl(id),
  {
    ...options,
    method: 'POST'


  }
)


  const body = [204, 205, 304].includes(res.status) ? null : await res.text();
  if (!res.ok) {

    const err: globalThis.Error & {info?: void, status?: number} = new globalThis.Error();
    err.status = res.status;
    try {
      err.info = body ? JSON.parse(body) : {};
    } catch (cause) {
      Object.defineProperty(err, 'cause', { value: cause, configurable: true, writable: true });
    }
    throw err;
  }
  const data: void = body ? JSON.parse(body) : undefined
  return data
}



export const getShipOrderUrl = (id: string,) => {




  return `/api/v1/orders/${encodeURIComponent(String(id))}/ship`
}

export const shipOrder = async (id: string, options?: RequestInit): Promise<void> => {

  const res = await fetch(getShipOrderUrl(id),
  {
    ...options,
    method: 'POST'


  }
)


  const body = [204, 205, 304].includes(res.status) ? null : await res.text();
  if (!res.ok) {

    const err: globalThis.Error & {info?: void, status?: number} = new globalThis.Error();
    err.status = res.status;
    try {
      err.info = body ? JSON.parse(body) : {};
    } catch (cause) {
      Object.defineProperty(err, 'cause', { value: cause, configurable: true, writable: true });
    }
    throw err;
  }
  const data: void = body ? JSON.parse(body) : undefined
  return data
}
