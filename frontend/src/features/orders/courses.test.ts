import assert from 'node:assert/strict'
import { test } from 'node:test'

import type { MenuItem } from '@/api/menu'
import type { Order, OrderItem } from '@/api/orders'
import { courseChoices, courseProgress, defaultCourse, destination, sendLabel } from './courses.ts'

const item = (course: number, status: OrderItem['status'], overrides: Partial<OrderItem> = {}) =>
  ({ id: `${course}-${status}`, course, status, quantity: 1, parentItemId: null, firesImmediately: false, firedAt: null, ...overrides }) as OrderItem
const draft = (course: number, overrides?: Partial<OrderItem>) => item(course, 'Draft', overrides)
const order = (currentCourse: number | null, ...items: OrderItem[]) => ({ currentCourse, items }) as Partial<Order> as Order
const dish = (course: number) => ({ defaultCourse: course }) as MenuItem

const labels = (...args: Parameters<typeof courseChoices>) => courseChoices(...args).map((c) => c.label)
const isServed = (i: OrderItem) => i.status === 'Served'

test('a course runs from its oldest open item, waits while on hold and is done when nothing is open', () => {
  const served = item(1, 'Served', { firedAt: '2026-01-05T18:00:00.000Z' })
  const cooking = item(1, 'InProgress', { firedAt: '2026-01-05T18:20:00.000Z' })
  const added = item(1, 'Pending', { firedAt: '2026-01-05T18:30:00.000Z' })

  assert.deepEqual(courseProgress([served, added, cooking], isServed), { state: 'now', firedAt: cooking.firedAt })
  assert.equal(courseProgress([item(2, 'Held')], isServed).state, 'waiting')
  assert.equal(courseProgress([served], isServed).state, 'done')
})

test('a dish goes into its own course until that was fired, then into the running one', () => {
  assert.equal(defaultCourse(order(null), dish(2)), 2)
  assert.equal(defaultCourse(order(2), dish(1)), 2)
  assert.equal(defaultCourse(order(2), dish(3)), 3)
})

test('an unsent item goes now once its course was overtaken', () => {
  assert.equal(destination(order(3), draft(2)), 3)
})

test('the choices are now, the courses still waiting and a new one, however many were served', () => {
  const served = [1, 2, 3, 4, 5, 6].map((course) => item(course, 'Served'))
  const added = draft(7)

  assert.deepEqual(labels(order(7, ...served, item(7, 'Pending'), item(8, 'Held'), added), [added], 7), ['Now', 'Course 8', 'New course'])
})

test('a new course gets the next free number', () => {
  const added = draft(1)

  assert.equal(courseChoices(order(1, item(1, 'Served'), item(4, 'Held'), added), [added], 1).at(-1)?.course, 5)
})

test('an item already alone in the last course is not offered another new one', () => {
  const added = draft(3)

  assert.deepEqual(labels(order(1, item(1, 'Pending'), added), [added], 3), ['Now', 'Course 3'])
})

test('there is no new course after the last one', () => {
  assert.deepEqual(labels(order(1, item(1, 'Pending'), item(20, 'Held')), [], 1), ['Now', 'Course 20'])
})

test('before the first send there is no running course to join', () => {
  assert.deepEqual(labels(order(null, draft(1)), [], 2), ['Course 1', 'Course 2'])
})

test('the send button says what goes now and what waits', () => {
  const fries = draft(1)
  const desserts = draft(3, { quantity: 2 })

  assert.equal(sendLabel(order(2, item(2, 'Pending'), fries, desserts)), 'Send 3: 1 now, 2 in Course 3')
  assert.equal(sendLabel(order(2, item(2, 'Pending'), desserts)), 'Send 2 in Course 3')
})

test('the first send starts the lowest course, and drinks always go now', () => {
  const wine = draft(3, { firesImmediately: true })

  assert.equal(sendLabel(order(null, wine, draft(2), draft(3))), 'Send 3: 2 now, 1 in Course 3')
  assert.equal(sendLabel(order(null, wine)), 'Send 1 now')
})
