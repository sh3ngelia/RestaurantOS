import { apiRequest } from './client'
import type { Allergen, VatRate } from './menu'
import type { StationType } from './stations'
import { parseUtc } from '@/lib/dates'

export type OrderStatus = 'Opened' | 'Closed' | 'Cancelled'
export type PaymentMethod = 'Cash' | 'Card'
export type OrderType = 'DineIn' | 'Takeaway' | 'Delivery'

/**
 * Draft: on the ticket, not sent. Held: sent, waiting for its course to be fired.
 * Pending: fired to the station. InProgress -> Ready -> Served. Cancelled ends it.
 */
export type OrderItemStatus = 'Draft' | 'Held' | 'Pending' | 'InProgress' | 'Ready' | 'Served' | 'Cancelled'

/** An instruction the guest chose, as it was when they ordered it. */
export interface OrderItemOption {
  optionId: string
  name: string
  surcharge: number
  allergens: Allergen[]
}

/** A dish, or a prepared side that belongs to one. Sides come right after their dish. */
export interface OrderItem {
  id: string
  menuItemId: string
  name: string
  unitPrice: number
  quantity: number
  totalPrice: number
  /** 1, 2, 3 and so on, as many as the order needs. */
  course: number
  /** The station the item was ordered for. */
  stationId: string
  stationName: string
  stationType: StationType
  allergens: Allergen[]
  seatNumber: number | null
  notes: string | null
  status: OrderItemStatus
  /** UTC ISO, normalised with "Z". */
  firedAt: string | null
  readyAt: string | null
  vatRate: VatRate
  vatPercent: number
  /** Set when a payment by items covered this line. */
  paymentId: string | null
  /** Their surcharges are in totalPrice, but not in unitPrice. */
  options: OrderItemOption[]
  /** The dish this is a side of. A side is changed, served, cancelled and paid with its dish only. */
  parentItemId: string | null
  /** The menu option a side was chosen as. */
  sideOptionId: string | null
  /** Its station gets it as soon as the order is sent, whatever its course. A side goes with its dish. */
  firesImmediately: boolean
}

export interface Payment {
  id: string
  amount: number
  tip: number
  method: PaymentMethod
  receivedByUserId: string
  paidAt: string
  amountTendered: number | null
  change: number | null
  itemIds: string[]
}

export interface Order {
  id: string
  orderNumber: string
  type: OrderType
  status: OrderStatus
  tableId: string | null
  tableNumber: number | null
  waiterId: string | null
  notes: string | null
  /** The course that is running: the one fired last. Null until something for a course was sent. */
  currentCourse: number | null
  totalAmount: number
  createdAt: string
  items: OrderItem[]
  /** Set when a manager voided the order. */
  voidReason?: string | null
  paidAmount: number
  /** Total minus payments; tips don't count. */
  balance: number
  tipAmount: number
  payments: Payment[]
}

/** Either an amount or the items it covers; the server works out the amount for items. */
export interface PaymentInput {
  amount: number | null
  itemIds: string[] | null
  method: PaymentMethod
  tip: number
  amountTendered: number | null
}

export interface ReceiptLine {
  quantity: number
  name: string
  unitPrice: number
  total: number
  vatLetter: string
  options: ReceiptOption[]
}

/** On top of the line's total; 0 without a surcharge. */
export interface ReceiptOption {
  name: string
  unitPrice: number
  total: number
  vatLetter: string
}

export interface ReceiptVatLine {
  letter: string
  percent: number
  net: number
  vat: number
  gross: number
}

export interface ReceiptPayment {
  method: PaymentMethod
  amount: number
  tip: number
  amountTendered: number | null
  change: number | null
  receivedBy: string | null
}

export interface Receipt {
  restaurantName: string
  restaurantAddress: string[]
  orderNumber: string
  tableNumber: number | null
  waiterName: string | null
  /** Berlin wall-clock time without an offset: show it as it is. */
  issuedAt: string
  lines: ReceiptLine[]
  total: number
  vat: ReceiptVatLine[]
  payments: ReceiptPayment[]
  paidAmount: number
  balance: number
  tipAmount: number
  notice: string
}

export interface AddItemInput {
  menuItemId: string
  quantity: number
  /** Null for where the dish goes by default. */
  course: number | null
  notes: string | null
  seatNumber: number | null
  optionIds?: string[]
}

/** Everything that can still change on an unsent item. Without optionIds the options stay as they are. */
export type UpdateItemInput = Omit<AddItemInput, 'menuItemId'> & { course: number }

/** Item-level actions exposed as POST /api/orders/{id}/items/{itemId}/{action}. */
export type ItemAction = 'serve' | 'undo-serve' | 'cancel' | 'start' | 'ready' | 'undo-ready'

const BASE = '/api/orders'

const utc = (iso: string | null | undefined) => (iso ? parseUtc(iso).toISOString() : null)

/** Pins every timestamp to UTC and fills lists older responses may omit. */
function normalise(order: Order): Order {
  return {
    ...order,
    createdAt: utc(order.createdAt) ?? order.createdAt,
    payments: order.payments ?? [],
    items: (order.items ?? []).map((item) => ({
      ...item,
      allergens: item.allergens ?? [],
      options: item.options ?? [],
      parentItemId: item.parentItemId ?? null,
      sideOptionId: item.sideOptionId ?? null,
      firedAt: utc(item.firedAt),
      readyAt: utc(item.readyAt),
    })),
  }
}

const post = async (path: string, body?: unknown) =>
  normalise(await apiRequest<Order>(path, { method: 'POST', body }))

export const ordersApi = {
  /** Open orders, optionally for one table. */
  listOpen: async (tableId?: string, signal?: AbortSignal) => {
    const query = tableId ? `?tableId=${encodeURIComponent(tableId)}` : ''
    return (await apiRequest<Order[]>(`${BASE}${query}`, { signal })).map(normalise)
  },
  get: async (id: string, signal?: AbortSignal) => normalise(await apiRequest<Order>(`${BASE}/${id}`, { signal })),
  open: (tableId: string, notes: string | null = null) => post(BASE, { tableId, notes }),
  addItem: (id: string, input: AddItemInput) => post(`${BASE}/${id}/items`, input),
  updateQuantity: async (id: string, itemId: string, quantity: number) =>
    normalise(await apiRequest<Order>(`${BASE}/${id}/items/${itemId}`, { method: 'PATCH', body: { quantity } })),
  updateItem: async (id: string, itemId: string, input: UpdateItemInput) =>
    normalise(await apiRequest<Order>(`${BASE}/${id}/items/${itemId}`, { method: 'PUT', body: input })),
  /** Unsent dishes only; their sides go with them. */
  moveItems: (id: string, itemIds: string[], course: number) => post(`${BASE}/${id}/items/move`, { itemIds, course }),
  removeItem: async (id: string, itemId: string) =>
    normalise(await apiRequest<Order>(`${BASE}/${id}/items/${itemId}`, { method: 'DELETE' })),
  send: (id: string) => post(`${BASE}/${id}/send`),
  fireNext: (id: string) => post(`${BASE}/${id}/fire-next`),
  itemAction: (id: string, itemId: string, action: ItemAction) => post(`${BASE}/${id}/items/${itemId}/${action}`),
  /** Marks the fired ones among these items ready and leaves the rest, such as items on hold, as they are. */
  markReady: (id: string, itemIds: string[]) => post(`${BASE}/${id}/items/ready`, { itemIds }),
  close: (id: string) => post(`${BASE}/${id}/close`),
  cancel: (id: string) => post(`${BASE}/${id}/cancel`),
  /** Manager only: cancels everything not yet served, with a reason. */
  voidOrder: (id: string, reason: string) => post(`${BASE}/${id}/void`, { reason }),
  pay: (id: string, input: PaymentInput) => post(`${BASE}/${id}/payments`, input),
  receipt: (id: string, signal?: AbortSignal) => apiRequest<Receipt>(`${BASE}/${id}/receipt`, { signal }),
}

export const orderKeys = {
  all: ['orders'] as const,
  open: () => [...orderKeys.all, 'open'] as const,
  detail: (id: string) => [...orderKeys.all, 'detail', id] as const,
  receipt: (id: string) => [...orderKeys.all, 'receipt', id] as const,
}
