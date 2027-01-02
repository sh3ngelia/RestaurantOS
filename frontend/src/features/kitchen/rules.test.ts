import assert from 'node:assert/strict'
import { test } from 'node:test'

import { doneTickets, isFinished, isHighlighted, needsDish, nextAction, orderForDisplay, placeInColumns, readyToGo, summariseDishes, tableList, ticketCourses } from './rules.ts'
import { line, ticket } from './test-tickets.ts'

const nothingPinned = new Set<string>()
const ids = (tickets: { orderId: string }[]) => tickets.map((t) => t.orderId)

test('at a station a tap starts an item, and the next one makes it ready', () => {
  assert.equal(nextAction(line(), 'station'), 'start')
  assert.equal(nextAction(line({ status: 'InProgress' }), 'station'), 'ready')
})

test('on the pass one tap makes an item ready, started or not', () => {
  assert.equal(nextAction(line(), 'pass'), 'ready')
  assert.equal(nextAction(line({ status: 'InProgress' }), 'pass'), 'ready')
})

test('a tap does nothing to items on hold or ready', () => {
  for (const screen of ['station', 'pass'] as const) {
    assert.equal(nextAction(line({ status: 'Held' }), screen), null)
    assert.equal(nextAction(line({ status: 'Ready' }), screen), null)
  }
})

test('a ticket with an item on hold is not done, though everything fired is', () => {
  const waiting = ticket('a', [line({ status: 'Ready' }), line({ status: 'Held', course: 2 })])

  assert.equal(isFinished(waiting, 'station'), false)
  assert.deepEqual(doneTickets([waiting], 'station', nothingPinned), [])
})

test('pinned tickets come first, then open ones, then finished ones', () => {
  const tickets = [
    ticket('finished', [line({ status: 'Served' })]),
    ticket('older', [line()]),
    ticket('newer', [line()]),
    ticket('pinned', [line()]),
    ticket('pinned and finished', [line({ status: 'Served' })]),
  ]

  const shown = orderForDisplay(tickets, 'pass', new Set(['pinned and finished', 'pinned']))

  assert.deepEqual(ids(shown), ['pinned', 'pinned and finished', 'older', 'newer', 'finished'])
})

test('a finished ticket stays out of the Done section while it is pinned', () => {
  const tickets = [ticket('a', [line({ status: 'Ready' })]), ticket('b', [line({ status: 'Ready' })])]

  assert.deepEqual(ids(doneTickets(tickets, 'station', new Set(['a']))), ['b'])
})

test('a course that was just fired is highlighted on a pinned ticket only', () => {
  const fired = line({ course: 2, firedAt: '2026-01-05T18:20:00.000Z' })

  assert.equal(isHighlighted(fired, true), true)
  assert.equal(isHighlighted(fired, false), false)
})

test('on a pinned ticket, items fired when they were sent or already started are not highlighted', () => {
  const started = line({ course: 2, firedAt: '2026-01-05T18:20:00.000Z', status: 'InProgress' })

  assert.equal(isHighlighted(line(), true), false)
  assert.equal(isHighlighted(started, true), false)
})

test('a ticket is grouped by course only, in numeric order, with add-ons inside their course', () => {
  const added = line({ roundNumber: 2, isNew: true })
  const courses = ticketCourses(ticket('a', [line({ course: 10, status: 'Held' }), line({ course: 2, status: 'Held' }), line(), added]), 'station')

  assert.deepEqual(courses.map((c) => [c.course, c.state, c.items.length]), [
    [1, 'now', 2],
    [2, 'waiting', 1],
    [10, 'waiting', 1],
  ])
})

test('a course is done at the station once its items are ready, on the pass once they are served', () => {
  const ready = ticket('a', [line({ status: 'Ready' })])

  assert.equal(ticketCourses(ready, 'station')[0]?.state, 'done')
  assert.equal(ticketCourses(ready, 'pass')[0]?.state, 'now')
})

test('a course is marked new only while everything in it is', () => {
  const sentAt = '2026-01-05T18:30:00.000Z'
  const added = line({ isNew: true, sentAt })

  assert.equal(ticketCourses(ticket('a', [added]), 'station')[0]?.addedAt, sentAt)
  assert.equal(ticketCourses(ticket('b', [line(), added]), 'station')[0]?.addedAt, null)
})

test('an add-on still being made does not hold back the dishes from before it', () => {
  const ready = line({ status: 'Ready', quantity: 2 })

  assert.deepEqual(readyToGo([ready, line({ roundNumber: 2 })]), { portions: 2, all: false })
  assert.deepEqual(readyToGo([ready, line()]), { portions: 0, all: false })
})

test('Make now adds up fired, unfinished items across tables', () => {
  const tickets = [
    ticket('a', [line({ quantity: 2 }), line({ name: 'Lobio', status: 'Ready' })]),
    ticket('b', [line({ quantity: 3, status: 'InProgress' }), line({ name: 'Pkhali' })], { tableNumber: 2 }),
  ]

  assert.deepEqual(summariseDishes(tickets).makeNow, [
    { name: 'Khinkali', total: 5, cooking: 3, tables: [1, 2], variants: [] },
    { name: 'Pkhali', total: 1, cooking: 0, tables: [2], variants: [] },
  ])
})

test('Prepare next counts only the course each order fires next', () => {
  const held = (course: number, name: string) => line({ status: 'Held', course, name })
  const tickets = [
    ticket('a', [held(2, 'Mtsvadi'), held(3, 'Churchkhela')], { nextCourse: 2 }),
    ticket('b', [held(3, 'Mtsvadi')], { nextCourse: 3, tableNumber: null }),
    // Its next course is another station's.
    ticket('c', [held(3, 'Mtsvadi')], { nextCourse: 2, tableNumber: 3 }),
  ]

  const { prepareNext } = summariseDishes(tickets)

  assert.deepEqual(prepareNext, [{ name: 'Mtsvadi', total: 2, cooking: 0, tables: [1, null], variants: [] }])
  assert.deepEqual(prepareNext.map(tableList), ['Table 1, takeaway'])
})

const steak = (doneness: string, quantity = 1) =>
  line({ name: 'Rib Eye', quantity, options: [{ name: doneness, allergens: [], isVariant: true }, { name: 'Pepper Sauce', allergens: [], isVariant: false }] })

test('steaks are counted by doneness, not by sauce', () => {
  const tickets = [ticket('a', [steak('Rare'), steak('Medium')]), ticket('b', [steak('Medium')])]

  const [dish] = summariseDishes(tickets).makeNow

  assert.equal(dish?.total, 3)
  assert.deepEqual(dish?.variants, [
    { name: 'Medium', count: 2 },
    { name: 'Rare', count: 1 },
  ])
})

test('a side is counted with the same dish ordered on its own', () => {
  const side = line({ name: 'Truffle Mash', sideOf: { dishName: 'Rib Eye', isBelowDish: false } })

  const { makeNow } = summariseDishes([ticket('a', [side, line({ name: 'Truffle Mash', quantity: 2 })])])

  assert.deepEqual(makeNow.map((d) => [d.name, d.total]), [['Truffle Mash', 3]])
})

test('the kitchen pass does not count a side that the bar makes', () => {
  const wine = line({ name: 'Saperavi', stationType: 'Bar', sideOf: { dishName: 'Rib Eye', isBelowDish: true } })

  const { makeNow } = summariseDishes([ticket('a', [steak('Rare'), wine])], 'Kitchen')

  assert.deepEqual(makeNow.map((d) => d.name), ['Rib Eye'])
})

test('a picked dish is on the tickets that still have to make it', () => {
  assert.equal(needsDish(ticket('a', [line({ status: 'Held' })]), 'Khinkali'), true)
  assert.equal(needsDish(ticket('b', [line({ status: 'Ready' })]), 'Khinkali'), false)
  assert.equal(needsDish(ticket('c', [line({ name: 'Lobio' })]), 'Khinkali'), false)
})

test('each ticket goes to the column that has room soonest', () => {
  assert.deepEqual(placeInColumns([500, 100, 300, 100, 100], 3), [0, 1, 2, 1, 1])
})

test('columns that are nearly level fill from the left', () => {
  assert.deepEqual(placeInColumns([260, 240, 200, 300, 300, 300], 3), [0, 1, 2, 0, 1, 2])
})

test('tickets keep the columns they had, and the ones after them fill up around them', () => {
  assert.deepEqual(placeInColumns([100, 400, 100, 100], 2, [0, 0, 1]), [0, 0, 1, 1])
})
