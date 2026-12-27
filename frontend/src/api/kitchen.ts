import { apiRequest } from './client'
import type { Allergen } from './menu'
import type { Course, OrderItemStatus } from './orders'
import type { StationType } from './stations'
import { parseUtc } from '@/lib/dates'

/** An instruction, made together with the dish. */
export interface KitchenOption {
  name: string
  allergens: Allergen[]
  /** The answer to a "choose 1" group such as the doneness: the kitchen counts these apart. */
  isVariant: boolean
}

/**
 * A line on a kitchen ticket. It stays on it, whatever its status, until the order is closed.
 * Held items were sent but wait for their course to be fired: they have no firedAt and can't be started.
 */
export interface KitchenTicketItem {
  /** Every order item on the line: identical ones share it, and an action applies to all of them. */
  itemIds: string[]
  name: string
  quantity: number
  course: Course
  seatNumber: number | null
  notes: string | null
  allergens: Allergen[]
  status: OrderItemStatus
  stationId: string
  stationName: string
  stationType: StationType
  /** Which send of the order it came with. */
  roundNumber: number
  /** When the waiter sent that round. UTC ISO, normalised with "Z". */
  sentAt: string
  /** From a later round than the ticket's first, and nobody has started it yet. */
  isNew: boolean
  /** UTC ISO, normalised with "Z". Null while the item is Held. */
  firedAt: string | null
  options: KitchenOption[]
  /** The prepared sides that go with a dish. Each has a line of its own on the ticket of its station. */
  sides: { name: string; stationName: string }[]
  /** Set on a side. Below its dish on the pass; at a station it stands alone, with the notes of its dish. */
  sideOf: { dishName: string; isBelowDish: boolean } | null
}

/**
 * One order as the kitchen sees it, with everything sent so far, limited to the station or type asked
 * for: never the whole order.
 */
export interface KitchenTicket {
  orderId: string
  orderNumber: string
  tableNumber: number | null
  waiterName: string | null
  /** The course fired last, and the one fired next, for the whole order: the next may be held at another station only. */
  currentCourse: Course | null
  nextCourse: Course | null
  /** When the oldest item still open on this screen was fired. UTC ISO, normalised with "Z"; null if nothing fired is left to do. */
  firedAt: string | null
  /** By round, then course. */
  items: KitchenTicketItem[]
}

/**
 * Which tickets a screen shows. The API enforces who may ask for what (403 with a `detail`):
 * - one station: Kitchen users Kitchen-type stations, Bar users Bar-type, Managers any;
 * - a pass for one station type (`?type=`): same rule by type;
 * - every station (`type: null`): Managers only.
 */
/** Today's average time from fired to ready, per item. Null when nothing has been marked ready yet. */
export interface KitchenStats {
  completedItems: number
  averageTicketSeconds: number | null
}

export type KitchenView = { kind: 'station'; stationId: string } | { kind: 'pass'; type: StationType | null }

const utc = (iso: string | null | undefined) => (iso ? parseUtc(iso).toISOString() : null)

/** The API's timestamps are .NET DateTimes; pin them to UTC like every other client here. */
function normalise(ticket: KitchenTicket): KitchenTicket {
  return {
    ...ticket,
    firedAt: utc(ticket.firedAt),
    items: (ticket.items ?? []).map((item) => ({
      ...item,
      allergens: item.allergens ?? [],
      options: item.options ?? [],
      sides: item.sides ?? [],
      sideOf: item.sideOf ?? null,
      sentAt: utc(item.sentAt) ?? item.sentAt,
      firedAt: utc(item.firedAt),
    })),
  }
}

export const kitchenApi = {
  /** The ticket waiting longest first. An add-on doesn't change a ticket's place while something else on it is open. */
  tickets: async (view: KitchenView, signal?: AbortSignal) => {
    const query =
      view.kind === 'station'
        ? `?stationId=${encodeURIComponent(view.stationId)}`
        : view.type
          ? `?type=${view.type}`
          : ''
    return (await apiRequest<KitchenTicket[]>(`/api/kitchen/tickets${query}`, { signal })).map(normalise)
  },
  /** `type: null` covers every station (Managers only). */
  stats: (type: StationType | null, signal?: AbortSignal) =>
    apiRequest<KitchenStats>(`/api/kitchen/stats${type ? `?type=${type}` : ''}`, { signal }),
}

export const kitchenKeys = {
  all: ['kitchen'] as const,
  /** ['kitchen', 'tickets', 'station' | 'pass', stationId | type | 'all'] */
  tickets: (view: KitchenView) =>
    [...kitchenKeys.all, 'tickets', view.kind, view.kind === 'station' ? view.stationId : (view.type ?? 'all')] as const,
  /** Under kitchenKeys.all, so the hub's OrderChanged refreshes it with the tickets. */
  stats: (type: StationType | null) => [...kitchenKeys.all, 'stats', type ?? 'all'] as const,
}
