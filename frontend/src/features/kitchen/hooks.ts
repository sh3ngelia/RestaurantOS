import { useEffect, useMemo, useSyncExternalStore } from 'react'
import { useMutation, useMutationState, useQuery, useQueryClient, type QueryClient, type QueryKey } from '@tanstack/react-query'

import { ApiError } from '@/api/errors'
import { kitchenApi, kitchenKeys, type KitchenTicket, type KitchenView } from '@/api/kitchen'
import type { StationType } from '@/api/stations'
import { orderKeys, ordersApi, type OrderItemStatus } from '@/api/orders'
import { useStations } from '@/features/stations/hooks'
import { parsePins, prunePins, readPins, subscribeToPins, togglePin, updatePins } from './pins'
import type { PinnedOrders } from './rules'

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

/** Start, ready or un-ready one line, or every remaining item when bumping a ticket. */
export interface AdvanceItems {
  orderId: string
  itemIds: string[]
  action: KitchenAction
}

const ADVANCE_KEY = ['kitchen', 'advance'] as const

/** Applies the change to one cached ticket list. Held items are never touched here. */
function patchTickets(tickets: KitchenTicket[] | undefined, { orderId, itemIds, action }: AdvanceItems) {
  const ids = new Set(itemIds)
  return tickets?.map((ticket) => {
    if (ticket.orderId !== orderId) return ticket
    const items = ticket.items.map((item) =>
      item.itemIds.some((id) => ids.has(id)) ? { ...item, status: STATUS_AFTER[action], isNew: false } : item,
    )
    return { ...ticket, items }
  })
}

function patchAllTicketCaches(queryClient: QueryClient, change: AdvanceItems) {
  const snapshot = queryClient.getQueriesData<KitchenTicket[]>({ queryKey: [...kitchenKeys.all, 'tickets'] })
  for (const [key, data] of snapshot) {
    queryClient.setQueryData<KitchenTicket[]>(key, patchTickets(data, change))
  }
  return snapshot as [QueryKey, KitchenTicket[] | undefined][]
}

/**
 * Optimistic: every cached ticket list (station and pass) changes at once and is rolled
 * back if the API refuses. Several items become ready in one request; starting or undoing a
 * line of identical items sends one each, and if any fails the refetch shows what went through.
 */
export function useAdvanceItems() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationKey: ADVANCE_KEY,
    mutationFn: async ({ orderId, itemIds, action }: AdvanceItems) => {
      if (action === 'ready' && itemIds.length > 1) {
        await ordersApi.markReady(orderId, itemIds)
        return
      }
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

// ── Pinning tickets ──────────────────────────────────────────────────────────

/**
 * The orders pinned on this device, on whichever screen, and a way to pin or unpin one. `screen` names the
 * view whose tickets these are; each time they load, pins of orders that have ended are cleaned up.
 */
export function usePins(screen: string, tickets: KitchenTicket[] | undefined, loadedAt: number) {
  const stored = useSyncExternalStore(subscribeToPins, readPins)
  const pinned: PinnedOrders = useMemo(() => new Set(Object.keys(parsePins(stored))), [stored])

  useEffect(() => {
    if (tickets) updatePins((pins) => prunePins(pins, screen, tickets.map((t) => t.orderId), loadedAt))
  }, [screen, tickets, loadedAt])

  const toggle = (orderId: string) => updatePins((pins) => togglePin(pins, orderId, { screen, pinnedAt: Date.now() }))
  return { pinned, toggle }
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
