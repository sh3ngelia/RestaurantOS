import { useLayoutEffect, useRef, type ReactNode, type RefObject } from 'react'

import type { KitchenTicket } from '@/api/kitchen'
import { placeInColumns } from '../rules'

const GAP = 10
export const TICKET_COLUMNS = 'grid grid-cols-[repeat(auto-fill,minmax(min(17rem,100%),1fr))] gap-x-2.5'

interface TicketColumnsProps {
  tickets: KitchenTicket[]
  label: string
  children: (ticket: KitchenTicket) => ReactNode
}

/**
 * Tickets of different heights, stacked in columns without gaps. The first row holds the oldest from left
 * to right, and each following ticket goes where there is room soonest. The list itself stays in order.
 */
export function TicketColumns({ tickets, label, children }: TicketColumnsProps) {
  const list = useRef<HTMLUListElement>(null)
  useStackedColumns(list, tickets.map((t) => t.orderId).join(' '))
  return (
    <ul ref={list} aria-label={label} className={`${TICKET_COLUMNS} auto-rows-[1px] grid-flow-dense`}>
      {tickets.map((ticket) => (
        <li key={ticket.orderId} className="self-start">
          {children(ticket)}
        </li>
      ))}
    </ul>
  )
}

/**
 * CSS has no such layout yet, so each ticket spans as many 1px rows as it is high. A ticket keeps its column
 * while it grows or shrinks, and also when others arrive or leave behind it: only then does nothing jump
 * sideways under a cook's finger.
 */
function useStackedColumns(list: RefObject<HTMLUListElement | null>, order: string) {
  const last = useRef<{ ids: string[]; columnCount: number; columns: number[] }>({ ids: [], columnCount: 0, columns: [] })

  useLayoutEffect(() => {
    const container = list.current
    const items = [...(container?.children ?? [])] as HTMLElement[]
    const ids = order.split(' ')

    function arrange() {
      const [first] = items
      if (!container || !first) return
      // Cleared first, or columns that no longer fit after a resize would still be counted.
      for (const item of items) item.style.gridColumnStart = ''
      const columnCount = Math.max(1, Math.round((container.clientWidth + GAP) / (first.offsetWidth + GAP)))
      const heights = items.map((item) => Math.ceil(item.getBoundingClientRect().height) + GAP)

      const before = last.current
      const moved = ids.findIndex((id, index) => id !== before.ids[index])
      const kept = columnCount === before.columnCount ? before.columns.slice(0, moved === -1 ? ids.length : moved) : []
      const columns = placeInColumns(heights, columnCount, kept)

      items.forEach((item, index) => {
        item.style.gridColumnStart = String((columns[index] ?? 0) + 1)
        item.style.gridRowEnd = `span ${heights[index]}`
      })
      last.current = { ids, columnCount, columns }
    }

    arrange()
    const observer = new ResizeObserver(arrange)
    for (const item of items) observer.observe(item)
    return () => observer.disconnect()
  }, [list, order])
}
