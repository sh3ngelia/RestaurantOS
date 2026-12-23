import { useMemo } from 'react'
import { useMutation, useMutationState, useQuery, useQueryClient, type QueryClient, type QueryKey } from '@tanstack/react-query'

import { ApiError } from '@/api/errors'
import { kitchenApi, kitchenKeys, type KitchenTicket, type KitchenView } from '@/api/kitchen'
import type { StationType } from '@/api/stations'
import { orderKeys, ordersApi, type OrderItemStatus } from '@/api/orders'
import { useStations } from '@/features/stations/hooks'

/** Tickets refresh on the hub's OrderChanged event; this slow refetch only covers a dropped connection. */
const FALLBACK_REFETCH_MS = 60_000

/**
 * The tickets for one view. `onForbidden` runs when the API refuses the view for this role (403),
 * at the moment the answer arrives, so the screen can switch away; 4xx answers aren't retried.
 */
export function useKitchenTickets(view: KitchenView | null, { onForbidden }: { onForbidden?: (error: ApiError) => void } = {}) {
  return useQuery({
    queryKey: view ? kitchenKeys.tickets(view) : [...kitchenKeys.all, 'tickets', 'none'],
    queryFn: async ({ signal }) => {
      try {
        return await kitchenApi.tickets(view as KitchenView, signal)
      } catch (error) {
        if (error instanceof ApiError && error.status === 403) onForbidden?.(error)
        throw error
      }
    },
    enabled: view !== null,
    refetchInterval: FALLBACK_REFETCH_MS,
    refetchOnWindowFocus: true,
  })
}

/** Today's average ticket time for one station type, or every station (`null`, Managers only). */
export function useKitchenStats(type: StationType | null) {
  return useQuery({
    queryKey: kitchenKeys.stats(type),
    queryFn: ({ signal }) => kitchenApi.stats(type, signal),
    refetchInterval: FALLBACK_REFETCH_MS,
    refetchOnWindowFocus: true,
  })
}

/** Active stations in display order, for the picker and the defaults. */
export function useActiveStations() {
  const query = useStations()
  const active = useMemo(() => (query.data ?? []).filter((s) => s.isActive), [query.data])
  return { ...query, active }
}

// ── Advancing items ──────────────────────────────────────────────────────────

export type KitchenAction = 'start' | 'ready' | 'undo-ready'

const STATUS_AFTER: Record<KitchenAction, OrderItemStatus> = {
  start: 'InProgress',
  ready: 'Ready',
  'undo-ready': 'InProgress',
}

/** Start, ready or un-ready one item, or every remaining item when bumping a ticket. */
export interface AdvanceItems {
  orderId: string
  itemIds: string[]
  action: KitchenAction
}

const ADVANCE_KEY = ['kitchen', 'advance'] as const

/**
 * Applies the change to one cached ticket list. Stations list Held, Pending and InProgress
 * items, so a ready item leaves the station screen (and an emptied ticket with it);
 * the passes keep it, marked Ready. Held items are never touched here.
 */
function patchTickets(tickets: KitchenTicket[] | undefined, isPass: boolean, { orderId, itemIds, action }: AdvanceItems) {
  if (!tickets) return tickets
  const ids = new Set(itemIds)
  return tickets.flatMap((ticket) => {
    // The order's other rounds are separate tickets and don't change.
    if (ticket.orderId !== orderId || !ticket.items.some((item) => ids.has(item.id))) return [ticket]
    const items = ticket.items
      .map((item) => (ids.has(item.id) ? { ...item, status: STATUS_AFTER[action] } : item))
      .filter((item) => isPass || item.status !== 'Ready')
    return items.length > 0 ? [{ ...ticket, isNew: false, items }] : []
  })
}

function patchAllTicketCaches(queryClient: QueryClient, change: AdvanceItems) {
  const snapshot = queryClient.getQueriesData<KitchenTicket[]>({ queryKey: [...kitchenKeys.all, 'tickets'] })
  for (const [key, data] of snapshot) {
    queryClient.setQueryData<KitchenTicket[]>(key, patchTickets(data, key[2] === 'pass', change))
  }
  return snapshot as [QueryKey, KitchenTicket[] | undefined][]
}

/**
 * Optimistic: every cached ticket list (station and pass) changes at once and is rolled
 * back if the API refuses. Bumping sends one request per item; if any fails, the whole
 * change rolls back and the refetch shows what actually went through.
 */
export function useAdvanceItems() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: ADVANCE_KEY,
    mutationFn: async ({ orderId, itemIds, action }: AdvanceItems) => {
      const results = await Promise.allSettled(itemIds.map((itemId) => ordersApi.itemAction(orderId, itemId, action)))
      const failure = results.find((r): r is PromiseRejectedResult => r.status === 'rejected')
      if (failure) throw failure.reason
    },
    onMutate: async (change) => {
      await queryClient.cancelQueries({ queryKey: kitchenKeys.all })
      return { snapshot: patchAllTicketCaches(queryClient, change) }
    },
    onError: (_error, _change, context) => {
      context?.snapshot.forEach(([key, data]) => queryClient.setQueryData(key, data))
    },
    onSettled: (_data, _error, { orderId }) => {
      // Only the last of several quick taps refetches, so an early response can't undo a later tap.
      if (queryClient.isMutating({ mutationKey: ADVANCE_KEY }) === 1) {
        void queryClient.invalidateQueries({ queryKey: kitchenKeys.all })
        void queryClient.invalidateQueries({ queryKey: orderKeys.open() })
        void queryClient.invalidateQueries({ queryKey: orderKeys.detail(orderId) })
      }
    },
  })
}

/** Item ids with a start, ready or undo request in flight, so a second tap can't skip a step. */
export function useItemsInFlight(): ReadonlySet<string> {
  const pending = useMutationState({
    filters: { mutationKey: ADVANCE_KEY, status: 'pending' },
    select: (mutation) => (mutation.state.variables as AdvanceItems | undefined)?.itemIds ?? [],
  })
  return useMemo(() => new Set(pending.flat()), [pending])
}

// ── Firing the next course ───────────────────────────────────────────────────

/**
 * Fire the order's next held course from the pass. Not optimistic: the server decides what
 * moves (stations that fire immediately are already out), so the screen waits for its answer.
 */
export function useFireNext() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (orderId: string) => ordersApi.fireNext(orderId),
    onSuccess: (order) => queryClient.setQueryData(orderKeys.detail(order.id), order),
    onSettled: (_data, _error, orderId) => {
      void queryClient.invalidateQueries({ queryKey: kitchenKeys.all })
      void queryClient.invalidateQueries({ queryKey: orderKeys.open() })
      void queryClient.invalidateQueries({ queryKey: orderKeys.detail(orderId) })
    },
  })
}
