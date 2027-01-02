import type { ReactNode } from 'react'

import type { KitchenTicket } from '@/api/kitchen'
import type { StationType } from '@/api/stations'
import { CourseSection } from '@/features/orders/components/CourseSection'
import { cn } from '@/lib/utils'
import type { KitchenAction } from '../hooks'
import { isHighlighted, isJustFired, isMadeHere, itemCount, lineKey, readyToGo, ticketCourses, type ScreenKind, type TicketCourse } from '../rules'
import { KitchenItem } from './KitchenItem'
import { NewTag } from './NewTag'

interface TicketCoursesProps {
  ticket: KitchenTicket
  screen: ScreenKind
  now: Date
  pinned: boolean
  inFlight: ReadonlySet<string>
  /** On a pass for one station type: a side that the other type makes can only be read. */
  type?: StationType | null
  /** Done courses start open. */
  startOpen?: boolean
  /** Left out where the items can only be read. */
  onAdvance?: (itemIds: string[], action: KitchenAction) => void
}

/** Everything on a ticket, course by course. An added item sits in its course with a tag that says when it came. */
export function TicketCourses({ ticket, screen, now, pinned, inFlight, type = null, startOpen, onAdvance }: TicketCoursesProps) {
  return ticketCourses(ticket, screen).map((block) => {
    const count = itemCount(block)
    return (
      <CourseSection
        key={block.course}
        large
        course={block.course}
        progress={block}
        now={now}
        startOpen={startOpen}
        summary={count > 0 ? `${count} ${count === 1 ? 'item' : 'items'}` : 'cancelled'}
        tags={<CourseTags block={block} screen={screen} pinned={pinned} />}
      >
        <ul className="divide-y divide-border">
          {block.items.map((item, index) => (
            // No rule between a dish and its sides: they go out together.
            <li key={lineKey(item)} className={cn(block.items[index + 1]?.sideOf?.isBelowDish && 'border-b-0')}>
              <KitchenItem
                item={item}
                tableNumber={ticket.tableNumber}
                screen={screen}
                highlighted={isHighlighted(item, pinned)}
                busy={inFlight.has(lineKey(item))}
                onAdvance={onAdvance && isMadeHere(item, type) ? (action) => onAdvance(item.itemIds, action) : undefined}
              />
            </li>
          ))}
        </ul>
      </CourseSection>
    )
  })
}

function CourseTags({ block, screen, pinned }: { block: TicketCourse; screen: ScreenKind; pinned: boolean }) {
  const ready = screen === 'pass' ? readyToGo(block.items) : null
  let note: ReactNode = null
  if (ready && ready.portions > 0) note = ready.all ? 'Ready to go' : `${ready.portions} ready to go`
  else if (pinned && block.items.some(isJustFired)) note = 'Just fired'

  return (
    <>
      {block.addedAt && <NewTag sentAt={block.addedAt} />}
      {note && <span className="rounded-sm border border-current px-1 text-xs leading-4.5 font-semibold whitespace-nowrap">{note}</span>}
    </>
  )
}
