import type { Allergen, MenuItem, MenuItemOptionGroup } from '@/api/menu'
import type { Order, OrderItem, OrderItemStatus } from '@/api/orders'

/*
 * A dish and its prepared sides are order items of their own, since each has its own station. For the
 * waiter and the guest they are one thing, and these functions put them together.
 */

export const dishesOf = (order: Order) => order.items.filter((i) => i.parentItemId === null)
export const sidesOf = (order: Order, dish: OrderItem) => order.items.filter((i) => i.parentItemId === dish.id)

const toCents = (amount: number) => Math.round(amount * 100)

/** What the guest pays for a dish: its options and sides included. */
export const dishTotal = (order: Order, dish: OrderItem) =>
  [dish, ...sidesOf(order, dish)].reduce((sum, i) => sum + toCents(i.totalPrice), 0) / 100

/** One portion of an item with its instructions, but without its sides. */
export const unitTotal = (item: OrderItem) => (toCents(item.unitPrice) + item.options.reduce((sum, o) => sum + toCents(o.surcharge), 0)) / 100

/** A dish is ready once every part of it is, and being prepared as soon as anyone has started a part. */
export function dishStatus(order: Order, dish: OrderItem): OrderItemStatus {
  if (!['Pending', 'InProgress', 'Ready'].includes(dish.status)) return dish.status
  const parts = [dish, ...sidesOf(order, dish)]
  if (parts.every((i) => i.status === 'Ready')) return 'Ready'
  return parts.every((i) => i.status === 'Pending') ? 'Pending' : 'InProgress'
}

/** The parts a dish still waits for, while others are ready. */
export function missingParts(order: Order, dish: OrderItem): OrderItem[] {
  const parts = [dish, ...sidesOf(order, dish)]
  return parts.some((i) => i.status === 'Ready') ? parts.filter((i) => i.status === 'Pending' || i.status === 'InProgress') : []
}

/** "Medium, Pepper Sauce, Truffle Mash" */
export const optionNames = (order: Order, dish: OrderItem) =>
  [...dish.options, ...sidesOf(order, dish)].map((option) => option.name).join(', ')

// ── Choosing ─────────────────────────────────────────────────────────────────

/** Ids of the options picked for a dish. */
export type Choice = ReadonlySet<string>

export const chosenOn = (order: Order, line: OrderItem): Choice =>
  new Set([...line.options.map((o) => o.optionId), ...sidesOf(order, line).flatMap((side) => side.sideOptionId ?? [])])

export const sameChoice = (a: Choice, b: Choice) => a.size === b.size && [...a].every((id) => b.has(id))

const countIn = (group: MenuItemOptionGroup, chosen: Choice) => group.options.filter((o) => chosen.has(o.id)).length

export const isFull = (group: MenuItemOptionGroup, chosen: Choice) => countIn(group, chosen) >= group.maxChoices

/** Picks an option or takes it back. In a group with one choice, picking another replaces the first. */
export function toggleOption(group: MenuItemOptionGroup, chosen: Choice, optionId: string): Choice {
  const next = new Set(chosen)
  if (next.delete(optionId)) return next
  if (group.maxChoices === 1) group.options.forEach((o) => next.delete(o.id))
  else if (isFull(group, chosen)) return chosen
  return next.add(optionId)
}

export const unanswered = (groups: readonly MenuItemOptionGroup[], chosen: Choice) => groups.filter((g) => countIn(g, chosen) < g.minChoices)

const optionsOf = (dish: MenuItem | undefined) => dish?.optionGroups.flatMap((g) => g.options) ?? []

/** The chosen options that are still on the menu, with what they add to the price and to the allergens. */
export function chosenFromMenu(dish: MenuItem | undefined, chosen: Choice) {
  const options = optionsOf(dish).filter((o) => chosen.has(o.id))
  return {
    ids: options.map((o) => o.id),
    surcharge: options.reduce((sum, o) => sum + toCents(o.surcharge), 0) / 100,
    allergens: options.flatMap((o): Allergen[] => o.allergens),
  }
}
