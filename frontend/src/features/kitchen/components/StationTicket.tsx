import { useState } from 'react'
import { CheckCheck } from 'lucide-react'

import type { KitchenTicket } from '@/api/kitchen'
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog'
import { Button } from '@/components/ui/button'
import { courseLabel } from '@/features/orders/courses'
import type { KitchenAction } from '../hooks'
import { isDone, isHeld } from '../rules'
import { TicketCourses } from './TicketCourses'
import { TicketFrame, type TicketMarks } from './TicketFrame'

interface StationTicketProps extends TicketMarks {
  ticket: KitchenTicket
  now: Date
  inFlight: ReadonlySet<string>
  /** Opened from the Done section: its courses are what someone wants to see. */
  startOpen?: boolean
  onAdvance: (itemIds: string[], action: KitchenAction) => void
}

/**
 * A ticket on a station screen: tap a line to start it, tap again when it's ready, or bump the lot.
 * Held items have no actions and bumping leaves them alone. Finished items stay, greyed
 * out, and a ready one can be taken back until the order is closed.
 */
export function StationTicket({ ticket, now, inFlight, startOpen, onAdvance, ...marks }: StationTicketProps) {
  // What the cook saw when asked: an add-on that arrives meanwhile isn't bumped with it.
  const [toConfirm, setToConfirm] = useState<string[] | null>(null)
  const remaining = ticket.items.filter((i) => !isHeld(i) && !isDone(i, 'station')).flatMap((i) => i.itemIds)
  const bumping = remaining.some((id) => inFlight.has(id))

  return (
    <TicketFrame
      ticket={ticket}
      screen="station"
      now={now}
      {...marks}
      footer={
        remaining.length > 0 && (
          <Button
            size="sm"
            variant="outline"
            className="h-7 w-full text-sm"
            disabled={bumping}
            onClick={() => (marks.pinned ? setToConfirm(remaining) : onAdvance(remaining, 'ready'))}
          >
            <CheckCheck aria-hidden="true" />
            Bump ticket
            <span className="sr-only">
              , mark {remaining.length} {remaining.length === 1 ? 'item' : 'items'} ready
            </span>
          </Button>
        )
      }
    >
      <TicketCourses
        ticket={ticket}
        screen="station"
        now={now}
        pinned={marks.pinned}
        inFlight={inFlight}
        startOpen={startOpen}
        onAdvance={onAdvance}
      />

      <AlertDialog open={toConfirm !== null} onOpenChange={(open) => !open && setToConfirm(null)}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>
              Bump {ticket.tableNumber !== null ? `table ${ticket.tableNumber}` : `order #${ticket.orderNumber}`}?
            </AlertDialogTitle>
            <AlertDialogDescription>
              This ticket is pinned. Everything fired on it is marked ready, and it stays pinned.
              {ticket.nextCourse && ` ${courseLabel(ticket.nextCourse)} is still to come.`}
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>Not yet</AlertDialogCancel>
            <AlertDialogAction variant="default" onClick={() => toConfirm && onAdvance(toConfirm, 'ready')}>Bump ticket</AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </TicketFrame>
  )
}
