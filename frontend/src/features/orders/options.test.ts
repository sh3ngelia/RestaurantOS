import assert from 'node:assert/strict'
import { test } from 'node:test'

import type { MenuItemOptionGroup } from '@/api/menu'
import type { Order, OrderItem } from '@/api/orders'
import { chosenOn, dishStatus, dishTotal, missingParts, toggleOption, unanswered } from './options.ts'

const item = (id: string, overrides: Partial<OrderItem> = {}) =>
  ({ id, name: id, status: 'Pending', totalPrice: 0, options: [], parentItemId: null, sideOptionId: null, ...overrides }) as OrderItem
const order = (...items: OrderItem[]) => ({ items }) as Partial<Order> as Order

const group = (name: string, minChoices: number, maxChoices: number, options: string[]) =>
  ({ id: name, name, minChoices, maxChoices, options: options.map((id) => ({ id })) }) as MenuItemOptionGroup

const doneness = group('Doneness', 1, 1, ['rare', 'medium'])
const sauce = group('Sauce', 0, 2, ['pepper', 'butter', 'tkemali'])

test('another choice replaces the first in a group with one choice', () => {
  assert.deepEqual([...toggleOption(doneness, new Set(['rare', 'pepper']), 'medium')], ['pepper', 'medium'])
})

test('a full group takes no more until one is taken back', () => {
  const full = new Set(['pepper', 'butter'])

  assert.deepEqual([...toggleOption(sauce, full, 'tkemali')], ['pepper', 'butter'])
  assert.deepEqual([...toggleOption(sauce, full, 'pepper')], ['butter'])
})

test('only a required group has to be answered', () => {
  assert.deepEqual(unanswered([doneness, sauce], new Set()), [doneness])
  assert.deepEqual(unanswered([doneness, sauce], new Set(['rare'])), [])
})

test('the price of a dish includes its sides, to the cent', () => {
  const steak = item('steak', { totalPrice: 0.1 })

  assert.equal(dishTotal(order(steak, item('mash', { parentItemId: 'steak', totalPrice: 0.2 }), item('soup', { totalPrice: 5 })), steak), 0.3)
})

test('a dish is ready only when all its sides are', () => {
  const steak = item('steak', { status: 'Ready' })
  const mash = item('mash', { parentItemId: 'steak' })

  assert.equal(dishStatus(order(steak, mash), steak), 'InProgress')
  assert.deepEqual(missingParts(order(steak, mash), steak), [mash])
  assert.equal(dishStatus(order(steak, { ...mash, status: 'Ready' }), steak), 'Ready')
})

test('the choice of a line is its instructions and its sides', () => {
  const steak = item('steak', { options: [{ optionId: 'rare', name: 'Rare', surcharge: 0, allergens: [] }] })

  assert.deepEqual([...chosenOn(order(steak, item('mash', { parentItemId: 'steak', sideOptionId: 'mash-option' })), steak)], ['rare', 'mash-option'])
})
