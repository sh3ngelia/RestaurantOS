import { Flame, LoaderCircle } from 'lucide-react'

import type { KitchenTicket } from '@/api/kitchen'
import type { Course } from '@/api/orders'
import type { StationType } from '@/api/stations'
import { Button } from '@/components/ui/button'
import { notifyOrderError, useOrder } from '@/features/orders/hooks'
import { courseLabel, lastCourseReady } from '@/features/orders/rules'
import { useFireNext, type KitchenAction } from '../hooks'
import { isHeld, readyCourses, ticketRounds } from '../rules'
import { TicketFrame, type TicketMarks } from './TicketFrame'
import { TicketRounds } from './TicketRounds'

interface PassTicketProps extends TicketMarks {
  ticket: KitchenTicket
  /** The pass's station type; null on the one for every station. */
  type: StationType | null
  now: Date
  /** The people who own this type of station, and Managers, may mark items ready and take that back. */
  canAdvance: boolean
  /** Kitchen and Manager may fire the next held course. */
  canFire: boolean
  inFlight: ReadonlySet<string>
  onAdvance: (itemIds: string[], action: KitchenAction) => void
}

/**
 * An order on the pass: every fired item with its station and status, which courses can go, and the
 * held courses still to fire, with how long ago the course before them was ready. Served and cancelled
 * items stay on it until the order is closed.
 */
export function PassTicket({ ticket, type, now, canAdvance, canFire, inFlight, onAdvance, ...marks }: PassTicketProps) {
  const canGo = ticketRounds(ticket, 'pass').some((round) => readyCourses(round.items).length > 0)
  // Nothing on a bar screen is ever on hold, even when the kitchen's part of the order is.
  const heldCourse = ticket.items.some(isHeld) ? ticket.nextCourse : null

  return (
    <TicketFrame
      ticket={ticket}
      screen="pass"
      now={now}
      {...marks}
      highlight={canGo}
      footer={heldCourse && <FireNext ticket={ticket} course={heldCourse} now={now} canFire={canFire} />}
    >
      <TicketRounds
        ticket={ticket}
        screen="pass"
        now={now}
        pinned={marks.pinned}
        inFlight={inFlight}
        type={type}
        onAdvance={canAdvance ? onAdvance : undefined}
      />
    </TicketFrame>
  )
}

/**
 * "Fire course 2", with the chef's timing cue: when the course before it was last marked ready.
 * Ticket items carry no readyAt, so the cue comes from the order itself (GET /api/orders/{id}),
 * which OrderChanged keeps fresh like every other order query.
 */
function FireNext({ ticket, course, now, canFire }: { ticket: KitchenTicket; course: Course; now: Date; canFire: boolean }) {
  const order = useOrder(ticket.orderId).data
  const fire = useFireNext()
  const courseName = courseLabel(course).toLowerCase()
  const where = ticket.tableNumber !== null ? `table ${ticket.tableNumber}` : `order #${ticket.orderNumber}`

  const previous = order ? lastCourseReady(order) : null
  let cue: string | null = null
  if (previous) {
    const name = courseLabel(previous.course)
    if (previous.readyAt) {
      const minutes = Math.max(0, Math.floor((now.getTime() - Date.parse(previous.readyAt)) / 60_000))
      cue = `${name} ready ${minutes === 0 ? 'just now' : `${minutes} min ago`}`
    } else {
      cue = previous.done ? `${name} done` : `${name} not all ready yet`
    }
  }

  return (
    <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
      {cue && (
        <p className="px-0.5 text-xs font-medium text-foreground" aria-live="polite">
          {cue}
        </p>
      )}
      {canFire && (
        <Button
          size="sm"
          className="h-7 flex-1 px-2 text-sm"
          disabled={fire.isPending}
          aria-busy={fire.isPending}
          onClick={() =>
            fire.mutate(ticket.orderId, { onError: (error) => notifyOrderError(error, `Couldn't fire ${courseName} for ${where}`) })
          }
        >
          {fire.isPending ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : <Flame aria-hidden="true" />}
          Fire {courseName}
          <span className="sr-only"> for {where}</span>
        </Button>
      )}
    </div>
  )
}
