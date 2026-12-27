import type { Order } from '@/api/orders'
import { dishesOf } from './options'

/*
 * Bill arithmetic for the payment dialog. Everything is worked out in whole cents,
 * so parts and tips add up exactly; the server checks the amounts again.
 */

export type PaymentMode = 'full' | 'items' | 'equal' | 'custom'

export const PAYMENT_MODES: readonly { value: PaymentMode; label: string }[] = [
  { value: 'full', label: 'Full' },
  { value: 'items', label: 'By items' },
  { value: 'equal', label: 'Equal split' },
  { value: 'custom', label: 'Custom' },
]

const toCents = (amount: number) => Math.round(amount * 100)
const fromCents = (cents: number) => cents / 100

export const sumAmounts = (amounts: readonly number[]) => fromCents(amounts.reduce((sum, a) => sum + toCents(a), 0))

/** Equal parts of a bill; the last part takes the rounding remainder. */
export function splitEqually(total: number, guests: number): number[] {
  const totalCents = toCents(total)
  const part = Math.floor(totalCents / guests)
  return Array.from({ length: guests }, (_, i) => fromCents(i === guests - 1 ? totalCents - part * (guests - 1) : part))
}

/** The tip that takes the amount up to the next whole euro. */
export function roundUpTip(amount: number) {
  const cents = toCents(amount)
  return fromCents((Math.floor(cents / 100) + 1) * 100 - cents)
}

export function percentTip(amount: number, percent: number) {
  return fromCents(Math.round((toCents(amount) * percent) / 100))
}

/** Exact first, then the next round notes a guest is likely to hand over. */
export function cashSuggestions(due: number): number[] {
  const dueCents = toCents(due)
  const rounded = [500, 1000, 2000, 5000, 10000].map((note) => Math.ceil(dueCents / note) * note).filter((c) => c > dueCents)
  return [dueCents, ...new Set(rounded)].slice(0, 4).map(fromCents)
}

export const changeFor = (given: number, amount: number, tip: number) => fromCents(toCents(given) - toCents(amount) - toCents(tip))

export const tipToReach = (total: number, amount: number) => fromCents(toCents(total) - toCents(amount))

/** Dishes a guest can still pay for by item, each with its sides: not cancelled and not covered by an earlier payment by items. */
export const unpaidItems = (order: Order) => dishesOf(order).filter((i) => i.status !== 'Cancelled' && i.paymentId === null)
