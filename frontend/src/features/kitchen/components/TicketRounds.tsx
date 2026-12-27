import type { ReactNode } from 'react'

import type { KitchenTicket, KitchenTicketItem } from '@/api/kitchen'
import type { Course } from '@/api/orders'
import type { StationType } from '@/api/stations'
import { courseLabel } from '@/features/orders/rules'
import { formatElapsed, formatRestaurantTime } from '@/lib/dates'
import { STATUS_TONE_CLASSES } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import type { KitchenAction } from '../hooks'
import {
  TIME_STATE_TONES,
  groupByCourse,
  isHighlighted,
  isJustFired,
  isMadeHere,
  lineKey,
  readyCourses,
  splitHeld,
  ticketRounds,
  ticketTimeState,
  type ScreenKind,
} from '../rules'
import { KitchenItem } from './KitchenItem'

interface TicketRoundsProps {
  ticket: KitchenTicket
  screen: ScreenKind
  now: Date
  pinned: boolean
  inFlight: ReadonlySet<string>
  /** On a pass for one station type: a side that the other type makes can only be read. */
  type?: StationType | null
  /** Left out where the items can only be read. */
  onAdvance?: (itemIds: string[], action: KitchenAction) => void
}

/**
 * Everything on a ticket: the first round, then each add-on in its own block under "Added 23:06" with
 * its own waiting time. Within a round, fired items by course, then what is still on hold.
 */
export function TicketRounds({ ticket, screen, now, pinned, inFlight, type = null, onAdvance }: TicketRoundsProps) {
  const renderItem = (item: KitchenTicketItem, index: number, items: KitchenTicketItem[]) => (
    // No rule between a dish and its sides: they go out together.
    <li key={lineKey(item)} className={cn(items[index + 1]?.sideOf?.isBelowDish && 'border-b-0')}>
      <KitchenItem
        item={item}
        tableNumber={ticket.tableNumber}
        screen={screen}
        highlighted={isHighlighted(item, pinned)}
        busy={inFlight.has(lineKey(item))}
        onAdvance={onAdvance && isMadeHere(item, type) ? (action) => onAdvance(item.itemIds, action) : undefined}
      />
    </li>
  )

  return ticketRounds(ticket, screen).map((round, index) => {
    const { active, held } = splitHeld(round.items)
    const ready = screen === 'pass' ? readyCourses(round.items) : []
    const added = `Added ${formatRestaurantTime(new Date(round.sentAt))}`

    return (
      <section key={round.roundNumber} aria-label={index > 0 ? added : undefined}>
        {index > 0 && (
          <h3 className="flex items-baseline justify-between gap-2 border-y border-border-strong bg-foreground/6 px-2 text-xs leading-4.5 font-semibold tabular-nums">
            {added}
            {round.firedAt && (
              <span className={STATUS_TONE_CLASSES[TIME_STATE_TONES[ticketTimeState(now.getTime() - Date.parse(round.firedAt))]].text}>
                <span className="sr-only">Waiting for </span>
                {formatElapsed(round.firedAt, now)}
              </span>
            )}
          </h3>
        )}
        {groupByCourse(active).map(({ course, items }) => (
          <CourseItems
            key={course}
            course={course}
            note={ready.includes(course) ? 'Ready to go' : pinned && items.some(isJustFired) && 'Just fired'}
            pinned={pinned}
          >
            {items.map(renderItem)}
          </CourseItems>
        ))}
        {groupByCourse(held).map(({ course, items }) => (
          <CourseItems key={course} course={course} held>
            {items.map(renderItem)}
          </CourseItems>
        ))}
      </section>
    )
  })
}

interface CourseItemsProps {
  course: Course
  held?: boolean
  note?: ReactNode
  pinned?: boolean
  children: ReactNode
}

/** Held courses are muted and have no actions: the API refuses to start them until the course is fired. */
function CourseItems({ course, held = false, note, pinned = false, children }: CourseItemsProps) {
  const label = `${courseLabel(course)}${held ? ' on hold' : ''}`
  return (
    <section
      aria-label={label}
      className={cn('border-b border-border last:border-b-0', held && 'border-dashed bg-foreground/4')}
    >
      <h4 className="flex items-baseline justify-between gap-2 px-2 pt-0.5 text-xs leading-4 font-medium text-muted-foreground">
        {label}
        {note && <span className={cn('font-semibold', pinned ? 'text-foreground' : 'text-status-attention')}>{note}</span>}
      </h4>
      <ul className="divide-y divide-border">{children}</ul>
    </section>
  )
}
