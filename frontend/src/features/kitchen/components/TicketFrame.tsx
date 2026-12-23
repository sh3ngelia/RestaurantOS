import type { ReactNode } from 'react'

import type { KitchenTicket } from '@/api/kitchen'
import { StatusChip } from '@/components/StatusChip'
import { STATUS_TONE_CLASSES } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import {
  TICKET_LATE_MINUTES,
  TICKET_WARNING_MINUTES,
  TIME_STATE_TONES,
  addOnLabel,
  finishedLabel,
  formatTimer,
  isFinished,
  isHeldOnly,
  isNewAddOn,
  ticketKey,
  ticketTimeState,
  type ScreenKind,
  type TicketTimeState,
} from '../rules'

const FRAME_BORDER: Record<TicketTimeState, string> = {
  normal: 'border-border-strong',
  warning: 'border-status-attention',
  late: 'border-status-danger',
}

interface TicketFrameProps {
  ticket: KitchenTicket
  screen: ScreenKind
  now: Date
  /** Shown under the timer, e.g. "Ready to go" on the pass. */
  badge?: ReactNode
  /** Outlines the whole ticket in the accent (food ready to leave the pass). */
  highlight?: boolean
  footer?: ReactNode
  children: ReactNode
}

/**
 * A ticket's card: big table number, small order number and a ticking timer that changes colour
 * as it ages. A ticket with only held items has nothing cooking, so it is muted and has no timer.
 * Later rounds carry their add-on label, highlighted until someone starts them. A finished ticket
 * is greyed out.
 */
export function TicketFrame({ ticket, screen, now, badge, highlight = false, footer, children }: TicketFrameProps) {
  const finished = isFinished(ticket, screen)
  const onHold = !finished && (isHeldOnly(ticket, screen) || ticket.firedAt === null)
  const idle = finished || onHold
  const elapsed = ticket.firedAt ? now.getTime() - new Date(ticket.firedAt).getTime() : 0
  const state: TicketTimeState = idle ? 'normal' : ticketTimeState(elapsed)
  const tone = STATUS_TONE_CLASSES[TIME_STATE_TONES[state]]
  const where = ticket.tableNumber !== null ? `Table ${ticket.tableNumber}` : 'Takeaway'
  const headingId = `ticket-${ticketKey(ticket)}`
  const addOn = addOnLabel(ticket)
  const isNew = isNewAddOn(ticket, screen)

  return (
    <article
      aria-labelledby={headingId}
      className={cn(
        'flex flex-col overflow-hidden rounded-md border-2 transition-colors duration-150',
        idle ? 'border-border text-muted-foreground' : 'bg-card',
        onHold && 'border-dashed bg-card/50',
        finished && 'bg-muted/40',
        highlight || isNew ? 'border-status-attention' : !idle && FRAME_BORDER[state],
      )}
    >
      <header
        className={cn(
          'flex items-start justify-between gap-3 border-b border-border px-4 py-3',
          (state === 'warning' || isNew) && 'bg-status-attention/10',
          state === 'late' && 'bg-status-danger/10',
        )}
      >
        <div className="min-w-0">
          <h2 id={headingId} className="text-4xl leading-none font-bold tabular-nums">
            {ticket.tableNumber !== null ? (
              <>
                <span className="sr-only">Table </span>
                {ticket.tableNumber}
              </>
            ) : (
              <span className="text-2xl">Takeaway</span>
            )}
          </h2>
          <p className="mt-1.5 text-sm text-muted-foreground tabular-nums">
            #{ticket.orderNumber}
            <span className="sr-only">, {where}</span>
          </p>
          {addOn && (
            <StatusChip tone={isNew ? 'attention' : 'neutral'} className="mt-2 h-7 px-2 text-base tabular-nums">
              {addOn}
            </StatusChip>
          )}
        </div>
        <div className="flex flex-col items-end gap-1">
          {idle || !ticket.firedAt ? (
            <p className="text-xl leading-none font-semibold">{finished ? finishedLabel(ticket, screen) : 'On hold'}</p>
          ) : (
            <p className={cn('text-3xl leading-none font-semibold tabular-nums', state !== 'normal' && tone.text)}>
              <span className="sr-only">Open for </span>
              <time dateTime={ticket.firedAt}>{formatTimer(elapsed)}</time>
            </p>
          )}
          {state !== 'normal' && (
            <p className={cn('text-sm font-semibold', tone.text)}>
              {state === 'late' ? `Late, over ${TICKET_LATE_MINUTES} min` : `Over ${TICKET_WARNING_MINUTES} min`}
            </p>
          )}
          {badge}
        </div>
      </header>

      <div className="flex-1">{children}</div>

      {footer && <footer className="border-t border-border p-3">{footer}</footer>}
    </article>
  )
}
