import { useId, useState } from 'react'
import { ChevronDown, ChevronRight } from 'lucide-react'

import type { KitchenTicket } from '@/api/kitchen'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle, DialogTrigger } from '@/components/ui/dialog'
import { formatRestaurantTime } from '@/lib/dates'
import { cn } from '@/lib/utils'
import type { KitchenAction } from '../hooks'
import { itemCount, lastSentAt } from '../rules'
import { StationTicket } from './StationTicket'

const COLLAPSED_STORAGE_KEY = 'restaurantos.kitchen-display.done-collapsed'

function readCollapsed() {
  try {
    return localStorage.getItem(COLLAPSED_STORAGE_KEY) === 'true'
  } catch {
    return false
  }
}

interface DoneSectionProps {
  tickets: KitchenTicket[]
  now: Date
  inFlight: ReadonlySet<string>
  onAdvance: (ticket: KitchenTicket, itemIds: string[], action: KitchenAction) => void
  onPin: (orderId: string) => void
}

/**
 * The tickets a station has finished, one line each, at the end of its screen until their order is
 * closed. Collapsing it is remembered per device.
 */
export function DoneSection({ tickets, now, inFlight, onAdvance, onPin }: DoneSectionProps) {
  const headingId = useId()
  const listId = useId()
  const [collapsed, setCollapsed] = useState(readCollapsed)

  function toggle() {
    const next = !collapsed
    setCollapsed(next)
    try {
      localStorage.setItem(COLLAPSED_STORAGE_KEY, String(next))
    } catch {
      // Storage can be unavailable; the choice then lasts for this visit only.
    }
  }

  return (
    <section aria-labelledby={headingId} className="overflow-hidden rounded-md border border-border bg-card/50">
      <h2 id={headingId}>
        <button
          type="button"
          aria-expanded={!collapsed}
          aria-controls={listId}
          onClick={toggle}
          className="touch-target flex min-h-10 w-full items-center gap-3 px-3 py-1.5 text-left text-base font-semibold outline-none transition-colors duration-150 hover:bg-accent/50 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset"
        >
          Done{' '}
          <span className="flex-1 font-normal text-muted-foreground tabular-nums">{tickets.length}</span>
          <ChevronDown className={cn('size-5 shrink-0 transition-transform duration-150', !collapsed && 'rotate-180')} aria-hidden="true" />
        </button>
      </h2>
      <ul id={listId} hidden={collapsed} className="divide-y divide-border border-t border-border">
        {tickets.map((ticket) => (
          <li key={ticket.orderId}>
            <DoneTicket
              ticket={ticket}
              now={now}
              inFlight={inFlight}
              onAdvance={(itemIds, action) => onAdvance(ticket, itemIds, action)}
              onPin={() => onPin(ticket.orderId)}
            />
          </li>
        ))}
      </ul>
    </section>
  )
}

interface DoneTicketProps {
  ticket: KitchenTicket
  now: Date
  inFlight: ReadonlySet<string>
  onAdvance: (itemIds: string[], action: KitchenAction) => void
  onPin: () => void
}

/** The dialog lives in the row, so it closes by itself when an undo, a pin or the end of the order takes the row away. */
function DoneTicket({ ticket, now, inFlight, onAdvance, onPin }: DoneTicketProps) {
  const where = ticket.tableNumber !== null ? `Table ${ticket.tableNumber}` : 'Takeaway'
  const sentAt = formatRestaurantTime(new Date(lastSentAt(ticket)))
  const items = itemCount(ticket)

  return (
    <Dialog>
      <DialogTrigger className="touch-target flex min-h-9 w-full items-center gap-3 px-3 py-1.5 text-left text-sm whitespace-nowrap text-muted-foreground tabular-nums outline-none transition-colors duration-150 hover:bg-accent/50 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset">
        <span className="font-semibold sm:w-20">{where}</span>
        <span className="hidden sm:inline">#{ticket.orderNumber}</span>
        <span className="min-w-0 flex-1 truncate">{items === 0 ? 'Cancelled' : `${items} ${items === 1 ? 'item' : 'items'}`}</span>
        <span>
          <span className="sr-only">Last sent at </span>
          {sentAt}
        </span>
        <ChevronRight className="size-5 shrink-0" aria-hidden="true" />
      </DialogTrigger>
      <DialogContent closeLabel="Close ticket">
        <DialogHeader>
          <DialogTitle className="text-lg">{where}</DialogTitle>
          <DialogDescription>Last sent at {sentAt}</DialogDescription>
        </DialogHeader>
        <StationTicket ticket={ticket} now={now} inFlight={inFlight} onAdvance={onAdvance} pinned={false} onTogglePin={onPin} startOpen />
      </DialogContent>
    </Dialog>
  )
}
