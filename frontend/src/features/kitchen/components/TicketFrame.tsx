import type { ReactNode } from 'react'
import { Pin } from 'lucide-react'

import type { KitchenTicket } from '@/api/kitchen'
import { StatusChip } from '@/components/StatusChip'
import { Button } from '@/components/ui/button'
import { courseLabel } from '@/features/orders/courses'
import { formatElapsed, formatRestaurantTime } from '@/lib/dates'
import { STATUS_TONE_CLASSES } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import {
  TICKET_LATE_MINUTES,
  TIME_STATE_TONES,
  finishedLabel,
  firstSentAt,
  isFinished,
  isHeldOnly,
  newPortions,
  ticketTimeState,
  type ScreenKind,
  type TicketTimeState,
} from '../rules'

const FRAME_BORDER: Record<TicketTimeState, string> = {
  normal: 'border-border-strong',
  warning: 'border-status-attention',
  late: 'border-status-danger',
}

/** What a ticket can be marked with on this device. */
export interface TicketMarks {
  pinned: boolean
  onTogglePin: () => void
  /** Has the dish picked in the All day panel. */
  picked?: boolean
}

interface TicketFrameProps extends TicketMarks {
  ticket: KitchenTicket
  screen: ScreenKind
  now: Date
  /** Outlines the whole ticket in the accent (food ready to leave the pass). */
  highlight?: boolean
  footer?: ReactNode
  children: ReactNode
}

/**
 * A ticket's card. Two header lines: table, order number and the minutes waiting, which change colour as
 * they add up; then who sent it, when, and the course the order is at. A ticket with only held items has
 * nothing cooking, so it is muted and shows no time. A finished ticket is greyed out.
 */
export function TicketFrame({ ticket, screen, now, pinned, onTogglePin, picked = false, highlight = false, footer, children }: TicketFrameProps) {
  const finished = isFinished(ticket, screen)
  const onHold = !finished && isHeldOnly(ticket, screen)
  const idle = finished || onHold
  const state: TicketTimeState = idle || !ticket.firedAt ? 'normal' : ticketTimeState(now.getTime() - Date.parse(ticket.firedAt))
  const headingId = `ticket-${ticket.orderId}`
  const added = newPortions(ticket)
  const where = ticket.tableNumber !== null ? `table ${ticket.tableNumber}` : `order #${ticket.orderNumber}`

  return (
    <article
      aria-labelledby={headingId}
      className={cn(
        'flex flex-col overflow-hidden rounded-md border-2 transition-colors duration-150',
        idle ? 'border-border text-muted-foreground' : 'bg-card',
        onHold && 'border-dashed bg-card/50',
        finished && 'bg-muted/40',
        highlight ? 'border-status-attention' : !idle && FRAME_BORDER[state],
        pinned && 'bg-pinned',
        picked && 'ring-4 ring-foreground',
      )}
    >
      <header
        className={cn(
          'border-b border-border py-0.5 pr-1 pl-2',
          state === 'warning' && 'bg-status-attention/10',
          state === 'late' && 'bg-status-danger/10',
        )}
      >
        <div className="flex items-center gap-x-2">
          <h2 id={headingId} className="text-2xl leading-7 font-bold whitespace-nowrap tabular-nums">
            {ticket.tableNumber !== null ? (
              <>
                <span className="text-sm font-medium text-muted-foreground">Table </span>
                {ticket.tableNumber}
              </>
            ) : (
              'Takeaway'
            )}
          </h2>
          {/* "261227-003" is the day, then the count of that day. */}
          <p className="text-xs text-muted-foreground tabular-nums" title={`#${ticket.orderNumber}`}>
            #{ticket.orderNumber.slice(ticket.orderNumber.lastIndexOf('-') + 1)}
          </p>
          {added > 0 && <StatusChip tone="attention">+{added} new</StatusChip>}
          <p
            className={cn(
              'ml-auto font-semibold whitespace-nowrap tabular-nums',
              idle ? 'text-sm' : cn('text-lg', STATUS_TONE_CLASSES[TIME_STATE_TONES[state]].text),
            )}
          >
            {finished ? (
              finishedLabel(ticket, screen)
            ) : idle || !ticket.firedAt ? (
              'On hold'
            ) : (
              <>
                <span className="sr-only">{state === 'late' ? `Late, over ${TICKET_LATE_MINUTES} minutes. ` : ''}Waiting for </span>
                <time dateTime={ticket.firedAt}>{formatElapsed(ticket.firedAt, now)}</time>
              </>
            )}
          </p>
          <Button
            variant="ghost"
            size="icon-sm"
            aria-pressed={pinned}
            aria-label={`Pin ${where}`}
            title={pinned ? 'Unpin' : 'Pin'}
            onClick={onTogglePin}
            className={cn('size-7', pinned ? 'bg-foreground text-background hover:bg-foreground/85 hover:text-background' : 'text-muted-foreground')}
          >
            <Pin className={cn(pinned && 'fill-current')} aria-hidden="true" />
          </Button>
        </div>
        <p className="flex text-sm leading-4.5 whitespace-nowrap text-muted-foreground tabular-nums">
          {ticket.waiterName && (
            <span className="min-w-0 truncate" title={ticket.waiterName}>
              {ticket.waiterName}
            </span>
          )}
          <span className="shrink-0 whitespace-pre">
            {ticket.waiterName && ' · '}
            <span className="sr-only">first sent at </span>
            {formatRestaurantTime(new Date(firstSentAt(ticket)))}
            {ticket.currentCourse && ` · ${courseLabel(ticket.currentCourse)}`}
          </span>
        </p>
      </header>

      <div className="flex-1">{children}</div>

      {footer && <footer className="border-t border-border p-1">{footer}</footer>}
    </article>
  )
}
