import assert from 'node:assert/strict'
import { test } from 'node:test'

import { parsePins, prunePins, togglePin } from './pins.ts'

const HOUR = 60 * 60_000
const pinnedAt = 1_000_000
const pin = { screen: 'cold', pinnedAt }

test('a second tap removes the pin and leaves the others', () => {
  const pins = togglePin(togglePin({}, 'a', pin), 'b', pin)

  assert.deepEqual(togglePin(pins, 'a', pin), { b: pin })
})

test('the pin goes when the order has left the screen it was pinned on', () => {
  assert.deepEqual(prunePins({ ended: pin, open: pin }, 'cold', ['open'], pinnedAt + HOUR), { open: pin })
})

test('the pin of an open order stays, however old', () => {
  assert.deepEqual(prunePins({ open: pin }, 'cold', ['open'], pinnedAt + 100 * HOUR), { open: pin })
})

test('a screen that never had the order keeps its pin for a day', () => {
  assert.deepEqual(prunePins({ a: pin }, 'grill', [], pinnedAt + 23 * HOUR), { a: pin })
  assert.deepEqual(prunePins({ a: pin }, 'grill', [], pinnedAt + 25 * HOUR), {})
})

test('tickets loaded before the pin was set do not remove it', () => {
  assert.deepEqual(prunePins({ a: pin }, 'cold', [], pinnedAt - 1), { a: pin })
})

test('anything unreadable in storage is no pin', () => {
  assert.deepEqual(parsePins(null), {})
  assert.deepEqual(parsePins('not json'), {})
  assert.deepEqual(parsePins(JSON.stringify({ a: pin, b: 'x', c: { screen: 'cold' }, d: null })), { a: pin })
})
