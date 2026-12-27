import { useId } from 'react'
import { ChevronDown } from 'lucide-react'

import { cn } from '@/lib/utils'
import { portions, tableList, type DishCount, type DishSummary } from '../rules'

interface AllDayPanelProps {
  summary: DishSummary
  /** Beside the tickets, or a bar above them. */
  placement: 'side' | 'top'
  open: boolean
  onToggle: () => void
  /** The dish whose tickets are highlighted. */
  picked: string | null
  onPick: (dish: string) => void
}

/**
 * What the tickets on screen add up to, so a cook can make a dish for several tables in one go: what is
 * fired, and what the next courses will need. Beside the tickets on wide screens; collapsed, and on
 * narrower ones, a bar above them.
 */
export function AllDayPanel({ summary, placement, open, onToggle, picked, onPick }: AllDayPanelProps) {
  const headingId = useId()
  const contentId = useId()
  const side = placement === 'side'
  const preview = summary.makeNow.slice(0, 3)
  const counts = `${portions(summary.makeNow)} now · ${portions(summary.prepareNext)} next`
  const section = { side, picked, onPick }

  return (
    <section
      aria-labelledby={headingId}
      className={cn('overflow-hidden rounded-md border border-border-strong bg-card', side && 'sticky top-17 self-start')}
    >
      <h2 id={headingId}>
        <button
          type="button"
          aria-expanded={open}
          aria-controls={contentId}
          onClick={onToggle}
          className="touch-target flex min-h-9 w-full items-center gap-2 px-2.5 py-1 text-left outline-none transition-colors duration-150 hover:bg-accent/50 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset"
        >
          <span className="text-base font-semibold whitespace-nowrap">All day</span>
          <span className={cn('min-w-0 flex-1 truncate text-sm text-muted-foreground tabular-nums', side && 'text-right')}>
            {open || preview.length === 0
              ? counts
              : preview.map((dish) => `${dish.name} ${dish.total}`).join(' · ') +
                (summary.makeNow.length > preview.length ? ` · +${summary.makeNow.length - preview.length} more` : '')}
          </span>
          <ChevronDown className={cn('size-4 shrink-0 transition-transform duration-150', open && 'rotate-180')} aria-hidden="true" />
        </button>
      </h2>
      <div id={contentId} hidden={!open} className={cn(side && 'max-h-[calc(100dvh-8rem)] overflow-y-auto')}>
        <Dishes title="Make now" dishes={summary.makeNow} empty="Nothing to make" {...section} />
        <Dishes title="Prepare next" dishes={summary.prepareNext} empty="Nothing on hold" next {...section} />
      </div>
    </section>
  )
}

interface DishesProps extends Pick<AllDayPanelProps, 'picked' | 'onPick'> {
  title: string
  dishes: DishCount[]
  empty: string
  side: boolean
  /** Not to be made yet, so quieter. */
  next?: boolean
}

function Dishes({ title, dishes, empty, side, next = false, picked, onPick }: DishesProps) {
  const headingId = useId()
  return (
    <section aria-labelledby={headingId} className={cn('border-t border-border-strong', next && 'bg-foreground/4')}>
      <h3 id={headingId} className="flex justify-between gap-2 px-2.5 pt-1.5 pb-0.5 text-sm leading-5 font-semibold">
        {title}
        {dishes.length === 0 && <span className="font-normal text-muted-foreground">{empty}</span>}
      </h3>
      <ul
        className={cn(
          side
            ? 'divide-y divide-border'
            : // A grid: each dish draws its own bottom rule instead of dividers.
              'grid sm:grid-cols-2 lg:grid-cols-4 [&>li]:border-b [&>li]:border-border',
        )}
      >
        {dishes.map((dish) => {
          const isPicked = dish.name === picked
          return (
            <li key={dish.name} className="grid">
              <button
                type="button"
                aria-pressed={isPicked}
                onClick={() => onPick(dish.name)}
                className={cn(
                  'touch-target flex items-center gap-2 px-2.5 py-1 text-left outline-none transition-colors duration-150 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset',
                  isPicked ? 'bg-foreground text-background' : 'hover:bg-foreground/8',
                )}
              >
                <span className="min-w-0 flex-1 text-sm leading-snug font-semibold break-words">
                  <span className={cn(next && !isPicked && 'text-muted-foreground')}>{dish.name}</span>
                  {dish.variants.length > 0 && (
                    <span className={cn('block text-xs font-medium tabular-nums', next && !isPicked && 'text-muted-foreground')}>
                      {dish.variants.map((variant) => `${variant.count} ${variant.name}`).join(', ')}
                    </span>
                  )}
                  {dish.cooking > 0 && (
                    <span className={cn('block text-xs font-medium tabular-nums', !isPicked && 'text-status-active')}>{dish.cooking} in progress</span>
                  )}
                  {isPicked && <span className="block text-xs font-medium tabular-nums">{tableList(dish)}</span>}
                </span>
                <span className="text-xl leading-none font-bold tabular-nums">{dish.total}</span>
              </button>
            </li>
          )
        })}
      </ul>
    </section>
  )
}
