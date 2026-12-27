import type { KitchenTicket, KitchenTicketItem } from '@/api/kitchen'

const SENT_AT = '2026-01-05T18:00:00.000Z'

let nextId = 1

/** A fired starter from the first round, unless told otherwise. */
export function line(overrides: Partial<KitchenTicketItem> = {}): KitchenTicketItem {
  return {
    itemIds: [`item-${nextId++}`],
    name: 'Khinkali',
    quantity: 1,
    course: 'Course1',
    seatNumber: null,
    notes: null,
    allergens: [],
    status: 'Pending',
    stationId: 'hot',
    stationName: 'Hot',
    stationType: 'Kitchen',
    roundNumber: 1,
    sentAt: SENT_AT,
    isNew: false,
    firedAt: overrides.status === 'Held' ? null : SENT_AT,
    options: [],
    sides: [],
    sideOf: null,
    ...overrides,
  }
}

export function ticket(orderId: string, items: KitchenTicketItem[], overrides: Partial<KitchenTicket> = {}): KitchenTicket {
  return {
    orderId,
    orderNumber: '260105-001',
    tableNumber: 1,
    waiterName: null,
    currentCourse: 'Course1',
    nextCourse: null,
    firedAt: SENT_AT,
    items,
    ...overrides,
  }
}
