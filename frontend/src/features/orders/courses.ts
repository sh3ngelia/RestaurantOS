import type { MenuItem } from '@/api/menu'
import type { Order, OrderItem, OrderItemStatus } from '@/api/orders'
import { dishesOf } from './options.ts'

/*
 * Courses are plain numbers, as many as an order needs. These rules are shared by the waiter's order page
 * and the kitchen's tickets, so both show a course the same way.
 */

/** Mirrors Courses.Last in the API: only there to catch typos. */
export const LAST_COURSE = 20

export const courseLabel = (course: number) => `Course ${course}`

// ── What a course is doing ───────────────────────────────────────────────────

export type CourseState = 'now' | 'waiting' | 'done'

export interface CourseProgress {
  state: CourseState
  /** While it runs: when its oldest item that is still open was fired. */
  firedAt: string | null
}

/** Judged by the items that were sent; on a kitchen ticket only by those on that screen. */
export function courseProgress<T extends { status: OrderItemStatus; firedAt: string | null }>(
  items: readonly T[],
  isDone: (item: T) => boolean,
): CourseProgress {
  const open = items.filter((i) => !isDone(i))
  if (open.length === 0) return { state: 'done', firedAt: null }
  if (open.some((i) => i.status === 'Held')) return { state: 'waiting', firedAt: null }
  const [oldest] = open.flatMap((i) => i.firedAt ?? []).sort()
  return { state: 'now', firedAt: oldest ?? null }
}

// ── Where unsent items go ────────────────────────────────────────────────────

/** Where a dish goes unless the waiter says otherwise: into its own course, or the running one if that was already fired. */
export const defaultCourse = (order: Order, dish: MenuItem) => Math.max(dish.defaultCourse, order.currentCourse ?? 0)

/** The course an unsent item will be sent in. Another one may have been fired since it was added. */
export const destination = (order: Order, item: OrderItem) => Math.max(item.course, order.currentCourse ?? 0)

export interface CourseChoice {
  course: number
  label: string
}

/**
 * The places unsent items can go: the running course, those still waiting, and a new one after them all.
 * `own` is the course they are in now, null if they are in several.
 */
export function courseChoices(order: Order, moving: readonly OrderItem[], own: number | null): CourseChoice[] {
  const running = order.currentCourse ?? 0
  const movingIds = new Set(moving.map((i) => i.id))
  const others = dishesOf(order).filter((i) => !i.firesImmediately && !movingIds.has(i.id))
  const waiting = new Set(others.filter((i) => i.status === 'Held' || i.status === 'Draft').map((i) => i.course))
  if (own !== null) waiting.add(own)

  const newCourse = Math.max(running, ...others.map((i) => i.course)) + 1
  // Alone in the last course already: a new one would be no different.
  const offersNew = newCourse <= LAST_COURSE && (own === null || own < newCourse)

  return [
    ...(running > 0 ? [{ course: running, label: 'Now' }] : []),
    ...[...waiting]
      .filter((course) => course > running)
      .sort((a, b) => a - b)
      .map((course) => ({ course, label: courseLabel(course) })),
    ...(offersNew ? [{ course: newCourse, label: 'New course' }] : []),
  ]
}

/** What the send button will do: "Send 3" with "1 now" and "2 in Course 3", or just "Send 3 now" when they all go to one place. */
export function sendPreview(order: Order): { action: string; parts: string[] } {
  const drafts = dishesOf(order).filter((i) => i.status === 'Draft')
  // The first send of an order starts its lowest course.
  const running = order.currentCourse ?? Math.min(...drafts.filter((i) => !i.firesImmediately).map((i) => i.course))
  const counts = new Map<number, number>()
  for (const item of drafts) {
    const course = item.firesImmediately || item.course <= running ? 0 : item.course
    counts.set(course, (counts.get(course) ?? 0) + item.quantity)
  }

  const total = drafts.reduce((sum, i) => sum + i.quantity, 0)
  const parts = [...counts]
    .sort(([a], [b]) => a - b)
    .map(([course, count]) => `${count} ${course === 0 ? 'now' : `in ${courseLabel(course)}`}`)
  return parts.length === 1 ? { action: `Send ${parts[0]}`, parts: [] } : { action: `Send ${total}`, parts }
}

export function sendLabel(order: Order) {
  const { action, parts } = sendPreview(order)
  return parts.length > 0 ? `${action}: ${parts.join(', ')}` : action
}
