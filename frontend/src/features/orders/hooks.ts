import { useMutation, useMutationState, useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query'
import { toast } from 'sonner'

import { ApiError, getErrorMessage } from '@/api/errors'
import type { MenuItem } from '@/api/menu'
import {
  orderKeys,
  ordersApi,
  type AddItemInput,
  type ItemAction,
  type Order,
  type PaymentInput,
  type UpdateItemInput,
} from '@/api/orders'
import { reportKeys } from '@/api/reports'
import { tableKeys } from '@/api/tables'
import { unitTotal } from './options'
import { orderTotal, plainDraft } from './rules'

/**
 * Orders refresh when the hub sends OrderChanged (see src/realtime). This slow refetch is
 * only a fallback in case the connection drops and an event is missed.
 */
const FALLBACK_REFETCH_MS = 60_000

// ── Queries ──────────────────────────────────────────────────────────────────

export function useOpenOrders({ enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: orderKeys.open(),
    queryFn: ({ signal }) => ordersApi.listOpen(undefined, signal),
    enabled,
    refetchInterval: FALLBACK_REFETCH_MS,
    refetchOnWindowFocus: true,
  })
}

export function useOrder(id: string | undefined) {
  return useQuery({
    queryKey: orderKeys.detail(id ?? ''),
    queryFn: ({ signal }) => ordersApi.get(id as string, signal),
    enabled: !!id,
    // Stop the fallback refetch once the order is closed or cancelled.
    refetchInterval: (query) => (query.state.data && query.state.data.status !== 'Opened' ? false : FALLBACK_REFETCH_MS),
    refetchOnWindowFocus: true,
  })
}

// ── Errors ───────────────────────────────────────────────────────────────────

/** Domain-rule 400s and 409s carry a human-readable `detail`; show it as a toast. */
export function notifyOrderError(error: unknown, title: string) {
  if (error instanceof ApiError && error.status === 404) {
    toast.error('Not found', { description: 'That order or item no longer exists. The screen has been refreshed.' })
    return
  }
  toast.error(title, { description: getErrorMessage(error) })
}

// ── Cache ────────────────────────────────────────────────────────────────────

/** Writes the server's copy of an order to the detail cache and the open-orders list. */
function storeOrder(queryClient: QueryClient, order: Order) {
  queryClient.setQueryData(orderKeys.detail(order.id), order)
  queryClient.setQueryData<Order[]>(orderKeys.open(), (list) => {
    if (!list) return list
    const rest = list.filter((o) => o.id !== order.id)
    return order.status === 'Opened' ? [...rest, order] : rest
  })
}

// ── Mutations ────────────────────────────────────────────────────────────────

/**
 * Open an order on a table. On a free or held table this also seats it (the API does both in one
 * transaction), which is how a waiter seats a walk-in. A seated table with an open order is a 409.
 */
export function useStartOrder() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (tableId: string) => ordersApi.open(tableId),
    onSuccess: (order) => storeOrder(queryClient, order),
    onSettled: () => {
      // A 409 means someone else opened one; refresh so it appears.
      void queryClient.invalidateQueries({ queryKey: orderKeys.open() })
      // The table may have just been seated.
      void queryClient.invalidateQueries({ queryKey: tableKeys.all })
    },
  })
}

export function useAddItem() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ orderId, input }: { orderId: string; input: AddItemInput }) => ordersApi.addItem(orderId, input),
    onSuccess: (order) => storeOrder(queryClient, order),
  })
}

export function useUpdateItem() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ orderId, itemId, input }: { orderId: string; itemId: string; input: UpdateItemInput }) =>
      ordersApi.updateItem(orderId, itemId, input),
    onSuccess: (order) => storeOrder(queryClient, order),
  })
}

const quickAddKey = (orderId: string) => ['orders', 'quick-add', orderId] as const

/**
 * One tap adds one, as the menu has it. Taps run one after the other, so the second tap on a dish finds
 * the line the first one added and raises its quantity instead of adding another line.
 */
export function useQuickAdd(orderId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: quickAddKey(orderId),
    scope: { id: quickAddKey(orderId).join('-') },
    mutationFn: (dish: MenuItem) => {
      const order = queryClient.getQueryData<Order>(orderKeys.detail(orderId))
      const line = order && plainDraft(order, dish)
      return line
        ? ordersApi.updateQuantity(orderId, line.id, line.quantity + 1)
        : ordersApi.addItem(orderId, {
            menuItemId: dish.id,
            quantity: 1,
            course: null,
            seatNumber: null,
            notes: null,
          })
    },
    onSuccess: (order) => storeOrder(queryClient, order),
    onError: (error, dish) => notifyOrderError(error, `Couldn't add ${dish.name}`),
  })
}

/** Dishes tapped but not confirmed by the server yet, so the count on the menu answers every tap at once. */
export function usePendingQuickAdds(orderId: string): readonly string[] {
  return useMutationState({
    filters: { mutationKey: quickAddKey(orderId), status: 'pending' },
    select: (mutation) => (mutation.state.variables as MenuItem).id,
  })
}

export function useReceipt(id: string | undefined) {
  return useQuery({
    queryKey: orderKeys.receipt(id ?? ''),
    queryFn: ({ signal }) => ordersApi.receipt(id as string, signal),
    enabled: !!id,
  })
}

export function usePay() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ orderId, input }: { orderId: string; input: PaymentInput }) => ordersApi.pay(orderId, input),
    onSuccess: (order) => {
      storeOrder(queryClient, order)
      void queryClient.invalidateQueries({ queryKey: orderKeys.receipt(order.id) })
      void queryClient.invalidateQueries({ queryKey: reportKeys.all })
    },
    onSettled: (_data, _error, { orderId }) => void queryClient.invalidateQueries({ queryKey: orderKeys.detail(orderId) }),
  })
}

export type OrderAction =
  | { type: 'quantity'; itemId: string; quantity: number }
  | { type: 'remove'; itemId: string }
  | { type: 'move'; itemIds: string[]; course: number }
  | { type: 'send' }
  | { type: 'fireNext' }
  | { type: 'item'; itemId: string; action: ItemAction }
  | { type: 'ready'; itemIds: string[] }
  | { type: 'close' }
  | { type: 'cancel' }
  | { type: 'void'; reason: string }

/**
 * What the order will look like after the action, or null to wait for the server.
 * Only quantity, removal and the course of an unsent item are predicted: item status always
 * comes from the API's response, never from course or currentCourse on the client.
 */
function predict(order: Order, action: OrderAction): Order | null {
  let next: Order
  switch (action.type) {
    case 'quantity':
      next = {
        ...order,
        items: order.items.map((i) =>
          i.id === action.itemId || i.parentItemId === action.itemId
            ? { ...i, quantity: action.quantity, totalPrice: unitTotal(i) * action.quantity }
            : i,
        ),
      }
      break
    case 'remove':
      next = { ...order, items: order.items.filter((i) => i.id !== action.itemId && i.parentItemId !== action.itemId) }
      break
    case 'move':
      return {
        ...order,
        items: order.items.map((i) => (action.itemIds.includes(i.parentItemId ?? i.id) ? { ...i, course: action.course } : i)),
      }
    default:
      // Send, fire, serve, start, ready, cancel, close: status changes wait for the server.
      return null
  }
  const totalAmount = orderTotal(next.items)
  return { ...next, totalAmount, balance: totalAmount - next.paidAmount }
}

function run(order: Order, action: OrderAction): Promise<Order> {
  switch (action.type) {
    case 'quantity':
      return ordersApi.updateQuantity(order.id, action.itemId, action.quantity)
    case 'remove':
      return ordersApi.removeItem(order.id, action.itemId)
    case 'move':
      return ordersApi.moveItems(order.id, action.itemIds, action.course)
    case 'send':
      return ordersApi.send(order.id)
    case 'fireNext':
      return ordersApi.fireNext(order.id)
    case 'item':
      return ordersApi.itemAction(order.id, action.itemId, action.action)
    case 'ready':
      return ordersApi.markReady(order.id, action.itemIds)
    case 'close':
      return ordersApi.close(order.id)
    case 'cancel':
      return ordersApi.cancel(order.id)
    case 'void':
      return ordersApi.voidOrder(order.id, action.reason)
  }
}

const ORDER_MUTATION_KEY = ['orders', 'action'] as const

/**
 * Every change to an open order. Each endpoint returns the full order, which is stored
 * as-is. Changes to unsent items are optimistic (rolled back if refused); status changes
 * are shown only once the server has answered.
 */
export function useOrderAction() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: ORDER_MUTATION_KEY,
    mutationFn: ({ order, action }: { order: Order; action: OrderAction }) => run(order, action),
    onMutate: async ({ order, action }) => {
      const key = orderKeys.detail(order.id)
      await queryClient.cancelQueries({ queryKey: key })
      const previous = queryClient.getQueryData<Order>(key)
      const current = previous ?? order
      const optimistic = predict(current, action)
      if (optimistic) queryClient.setQueryData(key, optimistic)
      return { previous }
    },
    onError: (_error, { order }, context) => {
      if (context?.previous) queryClient.setQueryData(orderKeys.detail(order.id), context.previous)
    },
    onSuccess: (updated, { action }) => {
      storeOrder(queryClient, updated)
      // The floor shows order summaries; ending an order may also change the table.
      if (action.type === 'close' || action.type === 'cancel' || action.type === 'void') {
        void queryClient.invalidateQueries({ queryKey: tableKeys.all })
      }
    },
    onSettled: (_data, _error, { order }) => {
      // Only the last of several quick taps refetches, so an early response can't undo a later one.
      if (queryClient.isMutating({ mutationKey: ORDER_MUTATION_KEY }) === 1) {
        void queryClient.invalidateQueries({ queryKey: orderKeys.detail(order.id) })
        void queryClient.invalidateQueries({ queryKey: orderKeys.open() })
      }
    },
  })
}
