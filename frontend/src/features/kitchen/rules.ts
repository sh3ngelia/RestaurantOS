import type { KitchenTicket, KitchenTicketItem, KitchenView } from '@/api/kitchen'
import type { StationType } from '@/api/stations'
import type { Role } from '@/config/roles'
import type { StatusTone } from '@/lib/status-tones'
import { courseProgress, type CourseProgress } from '../orders/courses.ts'

// ── Ticket timing ────────────────────────────────────────────────────────────

/** A ticket open this long (since it was fired) turns to the warning state. */
export const TICKET_WARNING_MINUTES = 10
/** A ticket open this long is late. */
export const TICKET_LATE_MINUTES = 15

export type TicketTimeState = 'normal' | 'warning' | 'late'

export function ticketTimeState(elapsedMs: number): TicketTimeState {
  const minutes = elapsedMs / 60_000
  if (minutes >= TICKET_LATE_MINUTES) return 'late'
  if (minutes >= TICKET_WARNING_MINUTES) return 'warning'
  return 'normal'
}

/** Warning uses the accent (needs attention); late uses the danger colour. */
export const TIME_STATE_TONES: Record<TicketTimeState, StatusTone> = {
  normal: 'neutral',
  warning: 'attention',
  late: 'danger',
}

// ── Items ────────────────────────────────────────────────────────────────────

/** Kitchen wording: Pending means the item is waiting for a cook; Held, for its course to be fired. */
export const KITCHEN_STATUS_LABELS: Partial<Record<KitchenTicketItem['status'], string>> = {
  Held: 'On hold',
  Pending: 'Waiting',
  InProgress: 'Preparing',
  Ready: 'Ready',
  Served: 'Served',
  Cancelled: 'Cancelled',
}

export const KITCHEN_STATUS_TONES: Partial<Record<KitchenTicketItem['status'], StatusTone>> = {
  Held: 'muted',
  Pending: 'neutral',
  InProgress: 'active',
  Ready: 'attention',
  Served: 'muted',
  Cancelled: 'muted',
}

/** The kind of screen a ticket is on: it decides what a tap does, and when an item is finished there. */
export type ScreenKind = KitchenView['kind']

/** A station starts an item, then marks it ready. The pass only cares that it is ready, so one tap does it. Held items don't move. */
export function nextAction(item: KitchenTicketItem, screen: ScreenKind): 'start' | 'ready' | null {
  if (item.status === 'Pending') return screen === 'station' ? 'start' : 'ready'
  if (item.status === 'InProgress') return 'ready'
  return null
}

/** Served and cancelled items need nothing more. A station is finished with a ready item too; the pass still has to send it out. */
export const isDone = (item: KitchenTicketItem, screen: ScreenKind) =>
  item.status === 'Served' || item.status === 'Cancelled' || (screen === 'station' && item.status === 'Ready')

/** Nothing on the ticket is left to do on this screen; it stays, greyed out, until the order is closed. */
export const isFinished = (ticket: KitchenTicket, screen: ScreenKind) => ticket.items.every((i) => isDone(i, screen))

/** How many items were not cancelled, counted like on the order screens. A side below its dish isn't one more. */
export const itemCount = ({ items }: { items: readonly KitchenTicketItem[] }) => countPortions(items.filter((i) => i.status !== 'Cancelled'))

const countPortions = (items: readonly KitchenTicketItem[]) =>
  items.filter((i) => !i.sideOf?.isBelowDish).reduce((sum, i) => sum + i.quantity, 0)

/** The identity of a line: it keeps its first item for as long as it exists. */
export const lineKey = (item: KitchenTicketItem) => item.itemIds[0] as string

/** The label of a finished ticket. */
export function finishedLabel(ticket: KitchenTicket, screen: ScreenKind) {
  if (itemCount(ticket) === 0) return 'Cancelled'
  return screen === 'station' ? 'Done' : 'Served'
}

/** When the waiter first and last sent something to this screen for the order. */
export const firstSentAt = (ticket: KitchenTicket) => ticket.items.map((i) => i.sentAt).reduce((a, b) => (a < b ? a : b))
export const lastSentAt = (ticket: KitchenTicket) => ticket.items.map((i) => i.sentAt).reduce((a, b) => (a > b ? a : b))

/** Order ids of the tickets pinned on this device. */
export type PinnedOrders = ReadonlySet<string>

/** A station's finished tickets move to its Done section, unless someone pinned them to keep them in sight. */
export const isInDoneSection = (ticket: KitchenTicket, screen: ScreenKind, pinned: PinnedOrders) =>
  screen === 'station' && isFinished(ticket, screen) && !pinned.has(ticket.orderId)

/** The Done section, the latest first: the one to take back is most likely a recent one. */
export function doneTickets(tickets: readonly KitchenTicket[], screen: ScreenKind, pinned: PinnedOrders) {
  return tickets.filter((t) => isInDoneSection(t, screen, pinned)).sort((a, b) => lastSentAt(b).localeCompare(lastSentAt(a)))
}

// ── Courses ──────────────────────────────────────────────────────────────────

export interface TicketCourse extends CourseProgress {
  course: number
  items: KitchenTicketItem[]
  /** Set while the whole course is new: when it was added. */
  addedAt: string | null
}

/** The ticket's blocks, in course order. An add-on is part of its course, not a block of its own. */
export function ticketCourses(ticket: KitchenTicket, screen: ScreenKind): TicketCourse[] {
  return [...new Set(ticket.items.map((i) => i.course))]
    .sort((a, b) => a - b)
    .map((course) => {
      const items = ticket.items.filter((i) => i.course === course)
      const wanted = items.filter((i) => i.status !== 'Cancelled')
      const isNew = wanted.length > 0 && wanted.every((i) => i.isNew)
      return {
        course,
        items,
        addedAt: isNew ? wanted.map((i) => i.sentAt).reduce((a, b) => (a < b ? a : b)) : null,
        ...courseProgress(items, (i) => isDone(i, screen)),
      }
    })
}

/** Portions added after the first send that nobody has started yet. */
export const newPortions = (ticket: KitchenTicket) => countPortions(ticket.items.filter((i) => i.isNew))

/** Was on hold, its course has been fired since, and nobody has started it yet. */
export const isJustFired = (item: KitchenTicketItem) => item.status === 'Pending' && item.firedAt !== null && item.firedAt > item.sentAt

/** Add-ons on every ticket. On a pinned one also what was just fired: that is what it was pinned for. */
export const isHighlighted = (item: KitchenTicketItem, pinned: boolean) => item.isNew || (pinned && isJustFired(item))

// ── Held items ───────────────────────────────────────────────────────────────

export const isHeld = (item: KitchenTicketItem) => item.status === 'Held'

/** All that is left on the ticket waits for its course: shown muted, in its place among the others. */
export function isHeldOnly(ticket: KitchenTicket, screen: ScreenKind) {
  const open = ticket.items.filter((i) => !isDone(i, screen))
  return open.length > 0 && open.every(isHeld)
}

/** Pinned tickets, then open ones, then finished ones, each in the order the API sends them: the longest waiting first. */
export function orderForDisplay(tickets: readonly KitchenTicket[], screen: ScreenKind, pinned: PinnedOrders) {
  const rank = (ticket: KitchenTicket) => (pinned.has(ticket.orderId) ? 0 : isFinished(ticket, screen) ? 2 : 1)
  return [...tickets].sort((a, b) => rank(a) - rank(b))
}

/** Columns this close in height (in pixels, about a ticket's header) count as level. */
const LEVEL_WITHIN = 72

/**
 * Which column each ticket goes to, given their heights in display order: the one with room soonest, so an
 * older ticket is never well below a newer one. Level columns fill from the left, so a row reads in order.
 * The first tickets can keep a column they already have.
 */
export function placeInColumns(heights: readonly number[], columnCount: number, kept: readonly number[] = []): number[] {
  const bottoms = Array.from({ length: columnCount }, () => 0)
  return heights.map((height, index) => {
    const soonest = Math.min(...bottoms)
    const column = kept[index] ?? bottoms.findIndex((bottom) => bottom <= soonest + LEVEL_WITHIN)
    bottoms[column] = (bottoms[column] ?? 0) + height
    return column
  })
}

/**
 * Portions of a course the pass can send out now, and whether that is all that is left of it. What was sent
 * together goes out together, so an add-on still being made doesn't hold back the dishes from before it.
 */
export function readyToGo(items: readonly KitchenTicketItem[]): { portions: number; all: boolean } {
  const open = items.filter((i) => !isHeld(i) && !isDone(i, 'pass'))
  const ready = open.filter((item) => open.every((i) => i.roundNumber !== item.roundNumber || i.status === 'Ready'))
  return { portions: countPortions(ready), all: ready.length === open.length }
}

// ── All day ──────────────────────────────────────────────────────────────────

export interface DishCount {
  name: string
  total: number
  /** How many of them someone has already started. */
  cooking: number
  /** Where they go, in ticket order; null for a takeaway. */
  tables: (number | null)[]
  /** "2 Medium, 1 Rare": how many of each doneness, the most common first. Empty for a dish without one. */
  variants: { name: string; count: number }[]
}

export interface DishSummary {
  /** Fired and not ready yet. */
  makeNow: DishCount[]
  /** On hold in the course their order fires next. Later courses aren't counted yet. */
  prepareNext: DishCount[]
}

const isToMake = (item: KitchenTicketItem) => item.status === 'Pending' || item.status === 'InProgress'

/** A pass shows a dish with all its sides, also the ones the other pass makes. Those are counted and made ready there. */
export const isMadeHere = (item: KitchenTicketItem, type: StationType | null) => type === null || item.stationType === type

/**
 * How many of each dish the tickets add up to, largest first, so a cook can make them in one go.
 * `type` is the pass's station type; null on every other screen.
 */
export function summariseDishes(tickets: readonly KitchenTicket[], type: StationType | null = null): DishSummary {
  return {
    makeNow: countDishes(tickets, (item) => isMadeHere(item, type) && isToMake(item)),
    prepareNext: countDishes(tickets, (item, ticket) => isMadeHere(item, type) && isHeld(item) && item.course === ticket.nextCourse),
  }
}

function countDishes(tickets: readonly KitchenTicket[], counts: (item: KitchenTicketItem, ticket: KitchenTicket) => boolean) {
  const dishes = new Map<string, DishCount>()
  for (const ticket of tickets) {
    for (const item of ticket.items.filter((i) => counts(i, ticket))) {
      const dish = dishes.get(item.name) ?? { name: item.name, total: 0, cooking: 0, tables: [], variants: [] }
      dish.total += item.quantity
      if (!dish.tables.includes(ticket.tableNumber)) dish.tables.push(ticket.tableNumber)
      if (item.status === 'InProgress') dish.cooking += item.quantity
      countVariant(dish, item)
      dishes.set(item.name, dish)
    }
  }
  return [...dishes.values()].sort((a, b) => b.total - a.total || a.name.localeCompare(b.name))
}

function countVariant(dish: DishCount, item: KitchenTicketItem) {
  const name = item.options.filter((o) => o.isVariant).map((o) => o.name).join(', ')
  if (!name) return
  const variant = dish.variants.find((v) => v.name === name)
  if (variant) variant.count += item.quantity
  else dish.variants.push({ name, count: item.quantity })
  dish.variants.sort((a, b) => b.count - a.count || a.name.localeCompare(b.name))
}

/** "Table 9", "Tables 9, 12, takeaway". */
export function tableList({ tables }: DishCount) {
  const numbers = tables.filter((table) => table !== null).sort((a, b) => a - b)
  const names = numbers.length === 0 ? [] : [`${numbers.length === 1 ? 'Table' : 'Tables'} ${numbers.join(', ')}`]
  return [...names, ...(tables.includes(null) ? ['takeaway'] : [])].join(', ')
}

export const portions = (dishes: readonly DishCount[]) => dishes.reduce((sum, dish) => sum + dish.total, 0)

/** Whether the ticket still has this dish to make, now or in any later course. */
export const needsDish = (ticket: KitchenTicket, name: string) => ticket.items.some((i) => i.name === name && (isToMake(i) || isHeld(i)))

/** Station screens and the Kitchen pass get the all-day panel; the wider overviews don't. */
export function showsAllDay(view: KitchenView) {
  return view.kind === 'station' || view.type === 'Kitchen'
}

// ── Permissions ──────────────────────────────────────────────────────────────

/**
 * Kitchen, Bar and Manager use the Kitchen Display (see config/modules.ts); at a station, anyone
 * who can open it may start and ready items. On a pass, items are marked ready by the people who own
 * that type of station, or a Manager; Managers act on the all-stations view too.
 */
export function canAdvanceOnPass(role: Role, type: StationType | null) {
  if (role === 'Manager') return true
  return (type === 'Kitchen' && role === 'Kitchen') || (type === 'Bar' && role === 'Bar')
}

/** Firing the next course belongs to the Kitchen pass, for Kitchen and Manager. */
export function canFireFromPass(role: Role, type: StationType | null) {
  return type === 'Kitchen' && (role === 'Kitchen' || role === 'Manager')
}
