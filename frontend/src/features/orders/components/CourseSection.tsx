import { useState, type ReactNode } from 'react'
import { Check, ChevronDown } from 'lucide-react'

import { formatElapsed } from '@/lib/dates'
import { cn } from '@/lib/utils'
import type { CourseProgress, CourseState } from '../courses'

const STATE_LABELS: Record<CourseState, string> = { now: 'NOW', waiting: 'WAITING', done: 'DONE' }

/** Told apart by brightness first: the running course is the only bar in the text colour. */
const BAR: Record<CourseState | 'unsent', string> = {
  now: 'bg-foreground text-background',
  waiting: 'bg-status-waiting/15 font-semibold text-status-waiting',
  done: 'text-muted-foreground',
  unsent: 'bg-muted text-foreground',
}

interface CourseSectionProps {
  /** A number, or a name for what isn't part of a course. */
  course: number | string
  /** Null while nothing of it was sent. */
  progress: CourseProgress | null
  now: Date
  /** Small chips after the number. */
  tags?: ReactNode
  /** What the one line of a done course says about it. */
  summary: string
  /** The Fire button. */
  action?: ReactNode
  /** Kitchen screens: readable from two metres. */
  large?: boolean
  /** Where the ticket is only looked at, a done course starts open. */
  startOpen?: boolean
  children: ReactNode
}

/** A course under a full-width bar with its number, state and time. A done one is a single line that opens with a tap. */
export function CourseSection({ course, progress, now, tags, summary, action, large = false, startOpen = false, children }: CourseSectionProps) {
  const [open, setOpen] = useState(startOpen)
  const state = progress?.state ?? 'unsent'
  const done = state === 'done'
  // One that runs again after a late addition or an undo closes once more when it is done.
  if (!done && open !== startOpen) setOpen(startOpen)

  const name =
    typeof course === 'number' ? (
      <span className="whitespace-nowrap">
        <span className={cn('font-medium', large && !done && 'text-base')}>Course </span>
        {course}
      </span>
    ) : (
      <span className="whitespace-nowrap">{course}</span>
    )
  const bar = cn(
    'flex w-full flex-wrap items-center gap-x-2 text-left font-bold tabular-nums',
    large ? 'px-2 py-0.5' : 'px-4 py-1.5',
    done ? 'text-sm font-semibold' : large ? 'text-xl leading-7' : 'text-base leading-6',
    BAR[state],
  )

  return (
    <section aria-label={typeof course === 'number' ? `Course ${course}` : course}>
      <h3>
        {done ? (
          <button
            type="button"
            aria-expanded={open}
            onClick={() => setOpen(!open)}
            className={cn(
              bar,
              'touch-target outline-none transition-colors duration-150 hover:bg-accent/50 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset',
            )}
          >
            <Check className="size-4 shrink-0" strokeWidth={3} aria-hidden="true" />
            {name}
            <span className="min-w-0 truncate font-normal">{summary}</span>
            <span className="ml-auto">{STATE_LABELS.done}</span>
            <ChevronDown className={cn('size-4 shrink-0 transition-transform duration-150', open && 'rotate-180')} aria-hidden="true" />
          </button>
        ) : (
          <span className={bar}>
            {name}
            {tags}
            {progress && (
              <span className="ml-auto whitespace-nowrap">
                {STATE_LABELS[progress.state]}
                {progress.firedAt && <span className={cn('ml-1.5 font-semibold', large && 'text-lg')}>{formatElapsed(progress.firedAt, now)}</span>}
              </span>
            )}
            {action}
          </span>
        )}
      </h3>
      {(!done || open) && children}
    </section>
  )
}
