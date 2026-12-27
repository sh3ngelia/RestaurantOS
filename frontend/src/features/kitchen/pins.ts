/**
 * Tickets pinned on this device, by order id. They live in localStorage, so a pin belongs to the tablet
 * at the station and not to whoever is signed in.
 */
export interface Pin {
  /** The screen it was pinned on. Tickets stay on a screen until their order ends, so missing there means it has. */
  screen: string
  pinnedAt: number
}
export type Pins = Readonly<Record<string, Pin>>

export const PINS_STORAGE_KEY = 'restaurantos.kitchen-display.pins'

/** A pin from a screen this device no longer opens can't be checked against its tickets, so it goes after this. */
const UNSEEN_PIN_LIFETIME_MS = 24 * 60 * 60_000

function isPin(value: unknown): value is Pin {
  const pin = value as Partial<Pin> | null
  return typeof pin === 'object' && typeof pin?.screen === 'string' && typeof pin.pinnedAt === 'number'
}

export function parsePins(raw: string | null): Pins {
  try {
    const stored: unknown = JSON.parse(raw ?? '{}')
    return Object.fromEntries(Object.entries(stored ?? {}).filter((entry): entry is [string, Pin] => isPin(entry[1])))
  } catch {
    return {}
  }
}

export function togglePin(pins: Pins, orderId: string, pin: Pin): Pins {
  if (!(orderId in pins)) return { ...pins, [orderId]: pin }
  return Object.fromEntries(Object.entries(pins).filter(([id]) => id !== orderId))
}

/**
 * Drops the pins of ended orders, given the tickets a screen just loaded. Tickets loaded before the pin was
 * set (another window on this device may be ahead) say nothing about it.
 */
export function prunePins(pins: Pins, screen: string, openOrderIds: readonly string[], loadedAt: number): Pins {
  const kept = Object.entries(pins).filter(([orderId, pin]) => {
    if (openOrderIds.includes(orderId) || loadedAt <= pin.pinnedAt) return true
    return pin.screen !== screen && loadedAt - pin.pinnedAt < UNSEEN_PIN_LIFETIME_MS
  })
  return Object.fromEntries(kept)
}

// ── Storage ──────────────────────────────────────────────────────────────────

const listeners = new Set<() => void>()
/** Storage can be unavailable; pins then last for this visit only. */
let unsaved: string | null = null

/** The stored text rather than the pins, so React can tell whether anything changed. */
export function readPins(): string | null {
  try {
    return localStorage.getItem(PINS_STORAGE_KEY)
  } catch {
    return unsaved
  }
}

export function updatePins(change: (pins: Pins) => Pins) {
  const before = readPins()
  const after = JSON.stringify(change(parsePins(before)))
  if (after === (before ?? '{}')) return
  try {
    localStorage.setItem(PINS_STORAGE_KEY, after)
  } catch {
    unsaved = after
  }
  listeners.forEach((listener) => listener())
}

/** Also hears about changes from other windows on this device. */
export function subscribeToPins(listener: () => void) {
  listeners.add(listener)
  window.addEventListener('storage', listener)
  return () => {
    listeners.delete(listener)
    window.removeEventListener('storage', listener)
  }
}
