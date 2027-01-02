import type { KitchenTicketItem } from '@/api/kitchen'
import type { Allergen } from '@/api/menu'
import { StatusChip } from '@/components/StatusChip'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import type { KitchenAction } from '../hooks'
import { isDone, isHeld, isJustFired, nextAction, type ScreenKind } from '../rules'
import { NewTag } from './NewTag'
import { StatusMarker } from './StatusMarker'

/** Small tags that follow the dish name and wrap with it, so none is ever cut off. */
const INLINE_TAG = 'ml-1.5 inline-block align-[2px]'

/** Opaque, so allergens are as easy to read on a pinned or highlighted ticket as on any other. */
const ALLERGEN_TAG = 'rounded-sm border border-status-danger/40 bg-[color-mix(in_oklch,var(--status-danger)_10%,var(--card))] text-status-danger'

function KitchenAllergens({ allergens }: { allergens: Allergen[] }) {
  if (allergens.length === 0) return null
  return (
    <>
      <span className="sr-only">. Allergens: {allergens.join(', ')}.</span>
      {allergens.map((allergen) => (
        <span
          key={allergen}
          aria-hidden="true"
          className={cn(INLINE_TAG, ALLERGEN_TAG, 'px-1 text-xs leading-4 font-semibold')}
        >
          {allergen}
        </span>
      ))}
    </>
  )
}

interface KitchenItemProps {
  item: KitchenTicketItem
  /** Null for a takeaway. */
  tableNumber: number | null
  /** The pass also shows which station makes it. */
  screen: ScreenKind
  /** Added or fired since the cook last looked, and not started yet. */
  highlighted?: boolean
  /** A request for this item is in flight; taps are ignored until it settles. */
  busy?: boolean
  /** Left out where the item can only be read. */
  onAdvance?: (action: KitchenAction) => void
}

/**
 * One line on a ticket, and all of it is the control: at a station a tap starts the item and the next one
 * makes it ready, on the pass one tap does. Taking a ready item back is its own button, so one tap too many
 * can't undo it. A side is a line like any other: below its dish on the pass, on its own at its station.
 */
export function KitchenItem({ item, tableNumber, screen, highlighted = false, busy = false, onAdvance }: KitchenItemProps) {
  const action = nextAction(item, screen)
  const ready = item.status === 'Ready'
  const done = isDone(item, screen)
  // Held lines recede: the bar of their course says why. Allergens stay red regardless.
  const quiet = done || isHeld(item)
  const belowDish = item.sideOf?.isBelowDish ?? false

  const body = (
    <>
      <StatusMarker status={item.status} className="mt-px" />
      <span className={cn('min-w-6.5 shrink-0 leading-5.5 font-bold tabular-nums', belowDish ? 'text-base' : 'text-xl', quiet && 'text-muted-foreground')}>
        {item.quantity}×
      </span>
      <span className="min-w-0 flex-1 leading-5.5">
        <span
          className={cn(
            'leading-5.5 break-words',
            belowDish ? 'text-base font-medium' : 'text-lg font-semibold',
            quiet && 'text-muted-foreground',
            item.status === 'Cancelled' && 'line-through',
          )}
        >
          {belowDish && <span aria-hidden="true">+ </span>}
          {item.name}
        </span>
        {item.isNew && !belowDish && <NewTag sentAt={item.sentAt} className={INLINE_TAG} />}
        {highlighted && isJustFired(item) && <span className="sr-only">, just fired</span>}
        {item.seatNumber !== null && !belowDish && <span className={cn(INLINE_TAG, 'text-sm leading-4 font-medium')}>Seat {item.seatNumber}</span>}
        <KitchenAllergens allergens={item.allergens} />
        {screen === 'pass' && <span className={cn(INLINE_TAG, 'text-xs leading-4 text-muted-foreground')}>{item.stationName}</span>}
        {item.status === 'Cancelled' && (
          <StatusChip tone="muted" className="ml-1.5 h-4.5 px-1 align-[2px]">
            Cancelled
          </StatusChip>
        )}
        {item.sideOf && !belowDish && (
          <span className="block text-sm leading-4.5 text-muted-foreground">
            for: {item.sideOf.dishName}, {tableNumber !== null ? `Table ${tableNumber}` : 'Takeaway'}
          </span>
        )}
        {item.options.map((option) => (
          <span key={option.name} className={cn('block pl-2 text-base leading-5 font-medium break-words', quiet && 'text-muted-foreground')}>
            + {option.name}
            <KitchenAllergens allergens={option.allergens} />
          </span>
        ))}
        {screen === 'station' &&
          item.sides.map((side) => (
            <span key={side.name} className="block pl-2 text-sm leading-4.5 break-words text-muted-foreground">
              + {side.name} ({side.stationName})
            </span>
          ))}
        {item.notes && (
          <span className={cn('block text-base leading-5 font-medium break-words', quiet ? 'text-muted-foreground' : 'text-foreground/85')}>
            {item.notes}
          </span>
        )}
      </span>
    </>
  )
  const lineClass = 'flex min-w-0 flex-1 items-start gap-1.5 px-2 py-px text-left touch:min-h-11 touch:py-2.5'
  const indent = belowDish && 'pl-7'

  return (
    <div
      className={cn(
        'flex items-center',
        item.status === 'InProgress' && 'bg-status-active/8',
        ready && !done && 'bg-status-attention/8',
        highlighted && 'bg-status-attention/15 shadow-[inset_4px_0_0_var(--status-attention)]',
      )}
    >
      {onAdvance && (action || ready) ? (
        // A ready line stays a button that does nothing, so the tap that finished it doesn't drop a keyboard user's focus.
        <button
          type="button"
          title={action === 'start' ? 'Start' : action === 'ready' ? 'Mark ready' : undefined}
          tabIndex={action ? undefined : -1}
          aria-disabled={!action || busy}
          aria-busy={busy}
          onClick={() => action && !busy && onAdvance(action)}
          className={cn(
            lineClass,
            indent,
            'outline-none transition-colors duration-150 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset',
            action ? 'cursor-pointer hover:bg-foreground/8 active:bg-foreground/12' : 'cursor-default',
          )}
        >
          {body}
        </button>
      ) : (
        <div className={cn(lineClass, indent)}>{body}</div>
      )}
      {onAdvance && ready && (
        <Button variant="outline" size="sm" className="mr-1.5 h-5.5 px-2 text-xs" onClick={() => onAdvance('undo-ready')} disabled={busy}>
          Undo
          <span className="sr-only">, {item.name} is not ready</span>
        </Button>
      )}
    </div>
  )
}
