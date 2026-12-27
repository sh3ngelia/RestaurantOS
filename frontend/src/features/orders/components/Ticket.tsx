import { useState, type ReactNode } from 'react'
import { AnimatePresence, motion } from 'motion/react'
import { ChefHat, Flame, HandPlatter, LoaderCircle, Pencil, Play, Send, Trash2, Undo2, X } from 'lucide-react'
import { toast } from 'sonner'

import type { Allergen } from '@/api/menu'
import { COURSES, type ItemAction, type Order, type OrderItem } from '@/api/orders'
import { AllergenBadges } from '@/components/AllergenBadges'
import { ConfirmDialog } from '@/components/ConfirmDialog'
import { QuantityStepper } from '@/components/QuantityStepper'
import { Button } from '@/components/ui/button'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { formatPrice } from '@/lib/format'
import { collapseMotion } from '@/lib/motion'
import { STATUS_TONE_CLASSES } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import { notifyOrderError, useOrderAction, type OrderAction } from '../hooks'
import { dishStatus, dishTotal, dishesOf, missingParts, sidesOf } from '../options'
import type { OrderPermissions } from '../permissions'
import {
  canCancelItem,
  canMarkReady,
  canServe,
  canStart,
  canUndoReady,
  canUndoServe,
  courseLabel,
  isEditable,
  isOpen,
  nextHeldCourse,
  unsentItems,
} from '../rules'
import { ItemStatusChip } from './ItemStatusChip'

const ITEM_ACTIONS: readonly ItemAction[] = ['serve', 'undo-serve', 'start', 'ready', 'undo-ready', 'cancel']

/** In-flight key for actions that wait for the server; null for optimistic ones. */
function busyKey(action: OrderAction): string | null {
  if (action.type === 'send' || action.type === 'fireNext') return action.type
  if (action.type === 'item') return `${action.itemId}:${action.action}`
  if (action.type === 'ready') return `${action.itemIds[0]}:ready`
  return null
}

interface TicketProps {
  order: Order
  permissions: OrderPermissions
  /** Changes an unsent line: its options, course, seat and notes. */
  onEdit: (item: OrderItem) => void
  className?: string
}

export function Ticket({ order, permissions, onEdit, className }: TicketProps) {
  const orderAction = useOrderAction()
  const [cancelling, setCancelling] = useState<{ open: boolean; item: OrderItem | null }>({ open: false, item: null })
  // Status changes wait for the server's answer; these keys mark what's in flight.
  const [busy, setBusy] = useState<ReadonlySet<string>>(() => new Set())
  const editable = isOpen(order)
  const unsent = unsentItems(order)
  const nextCourse = nextHeldCourse(order)
  const dishes = dishesOf(order)
  const lineCount = dishes.filter((i) => i.status !== 'Cancelled').length

  function act(action: OrderAction, success?: string, failure = "Couldn't update the ticket") {
    return orderAction.mutateAsync({ order, action }).then(
      () => {
        if (success) toast.success(success)
      },
      (error: unknown) => {
        notifyOrderError(error, failure)
        throw error
      },
    )
  }

  /** Fire-and-forget for taps that report their own errors. */
  const tap = (action: OrderAction, success?: string, failure?: string) => {
    const key = busyKey(action)
    if (key) setBusy((current) => new Set(current).add(key))
    act(action, success, failure)
      .catch(() => {
        // Reported by act(); any optimistic change has been rolled back.
      })
      .finally(() => {
        if (!key) return
        setBusy((current) => {
          const next = new Set(current)
          next.delete(key)
          return next
        })
      })
  }

  // Drinks first (every item on a Bar-type station, whatever its course), then kitchen items by course.
  const sections = [
    { key: 'drinks', label: 'Drinks', course: null, lines: dishes.filter((i) => i.stationType === 'Bar') },
    ...COURSES.map((course) => ({
      key: course,
      label: courseLabel(course),
      course,
      lines: dishes.filter((i) => i.stationType !== 'Bar' && i.course === course),
    })),
  ].filter((section) => section.lines.length > 0)

  return (
    <section
      aria-labelledby="ticket-heading"
      className={cn('flex min-h-0 flex-col rounded-md border border-border bg-card', className)}
    >
      <div className="flex items-baseline justify-between gap-3 border-b border-border px-4 py-2.5">
        <h2 id="ticket-heading" className="text-sm font-semibold">
          Ticket
        </h2>
        <p className="text-sm text-muted-foreground tabular-nums">
          {lineCount} {lineCount === 1 ? 'line' : 'lines'}
        </p>
      </div>

      <div className="min-h-0 flex-1 overflow-y-auto px-4">
        {order.items.length === 0 ? (
          <p className="py-10 text-center text-sm text-balance text-muted-foreground">
            {editable ? 'Tap a dish on the menu to start the ticket.' : 'Nothing was ordered.'}
          </p>
        ) : (
          sections.map(({ key, label, course, lines }) => {
            return (
              <div key={key} className="py-3 [&+&]:border-t [&+&]:border-border">
                <h3 className="mb-1 flex items-center justify-between text-xs font-medium text-muted-foreground">
                  {label}
                  {course !== null && order.currentCourse === course && editable && (
                    <span className="text-status-active">On now</span>
                  )}
                </h3>
                <ul className="divide-y divide-border">
                  <AnimatePresence initial={false}>
                    {lines.map((item) => (
                      <motion.li key={item.id} layout="position" {...collapseMotion} className="overflow-hidden">
                        <TicketLine
                          order={order}
                          item={item}
                          editable={editable}
                          permissions={permissions}
                          busyAction={ITEM_ACTIONS.find((a) => busy.has(`${item.id}:${a}`))}
                          onEdit={() => onEdit(item)}
                          onQuantity={(quantity) => tap({ type: 'quantity', itemId: item.id, quantity })}
                          onRemove={() => tap({ type: 'remove', itemId: item.id }, undefined, `Couldn't remove ${item.name}`)}
                          onServe={() => tap({ type: 'item', itemId: item.id, action: 'serve' }, `${item.name} served`)}
                          onStart={() => tap({ type: 'item', itemId: item.id, action: 'start' })}
                          onReady={() =>
                            tap({ type: 'ready', itemIds: [item.id, ...sidesOf(order, item).map((s) => s.id)] }, `${item.name} is ready`)
                          }
                          onUndoServe={() =>
                            tap({ type: 'item', itemId: item.id, action: 'undo-serve' }, `${item.name} is back to ready`)
                          }
                          onUndoReady={() => tap({ type: 'item', itemId: item.id, action: 'undo-ready' })}
                          onCancel={() => setCancelling({ open: true, item })}
                        />
                      </motion.li>
                    ))}
                  </AnimatePresence>
                </ul>
              </div>
            )
          })
        )}
      </div>

      <div className="space-y-2.5 border-t border-border px-4 py-3">
        <div className="flex items-baseline justify-between">
          <span className="text-sm text-muted-foreground">Total</span>
          <span className="text-lg font-semibold tabular-nums">{formatPrice(order.totalAmount)}</span>
        </div>
        {order.payments.length > 0 && (
          <dl className="space-y-0.5 text-sm">
            <div className="flex items-baseline justify-between text-muted-foreground">
              <dt>Paid{order.tipAmount > 0 && ` · tips ${formatPrice(order.tipAmount)}`}</dt>
              <dd className="tabular-nums">{formatPrice(order.paidAmount)}</dd>
            </div>
            <div className="flex items-baseline justify-between font-medium">
              <dt>Open</dt>
              <dd className="tabular-nums">{formatPrice(order.balance)}</dd>
            </div>
          </dl>
        )}
        {editable && (
          <div className="flex flex-col gap-2 sm:flex-row md:flex-col lg:flex-row">
            {nextCourse && (
              <Button
                variant="outline"
                size="lg"
                className="flex-1"
                disabled={busy.has('fireNext')}
                aria-busy={busy.has('fireNext')}
                onClick={() =>
                  tap({ type: 'fireNext' }, `${courseLabel(nextCourse)} fired`, "Couldn't fire the next course")
                }
              >
                {busy.has('fireNext') ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : <Flame aria-hidden="true" />}
                Fire {courseLabel(nextCourse).toLowerCase()}
              </Button>
            )}
            <Button
              size="lg"
              className="flex-1 max-md:hidden"
              disabled={unsent === 0 || busy.has('send')}
              aria-busy={busy.has('send')}
              onClick={() =>
                tap(
                  { type: 'send' },
                  `${unsent} ${unsent === 1 ? 'item' : 'items'} sent`,
                  "Couldn't send the ticket",
                )
              }
            >
              {busy.has('send') ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : <Send aria-hidden="true" />}
              {busy.has('send') ? 'Sending…' : unsent > 0 ? `Send ${unsent}` : 'Nothing to send'}
            </Button>
          </div>
        )}
      </div>

      {cancelling.item && (
        <ConfirmDialog
          open={cancelling.open}
          onOpenChange={(open) => setCancelling((s) => ({ ...s, open }))}
          title={`Cancel ${cancelling.item.quantity} × ${cancelling.item.name}?`}
          description={
            cancelling.item.status === 'Held'
              ? 'It has not been fired yet, so the kitchen will simply never start it.'
              : 'It has already gone to the station. Let them know it is no longer needed.'
          }
          confirmLabel="Cancel item"
          onConfirm={() => {
            const target = cancelling.item as OrderItem
            return act(
              { type: 'item', itemId: target.id, action: 'cancel' },
              `${target.name} cancelled`,
              `Couldn't cancel ${target.name}`,
            )
          }}
        />
      )}
    </section>
  )
}

interface TicketLineProps {
  order: Order
  /** A dish. Its sides are part of the line. */
  item: OrderItem
  editable: boolean
  permissions: OrderPermissions
  /** The item action waiting for the server, if any; the line's other actions pause meanwhile. */
  busyAction?: ItemAction
  onEdit: () => void
  onQuantity: (quantity: number) => void
  onRemove: () => void
  onServe: () => void
  onUndoServe: () => void
  onStart: () => void
  onReady: () => void
  onUndoReady: () => void
  onCancel: () => void
}

function TicketLine({
  order,
  item,
  editable,
  permissions,
  busyAction,
  onEdit,
  onQuantity,
  onRemove,
  onServe,
  onUndoServe,
  onStart,
  onReady,
  onUndoReady,
  onCancel,
}: TicketLineProps) {
  const pending = busyAction !== undefined
  const icon = (action: ItemAction, idle: ReactNode) =>
    busyAction === action ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : idle
  const draft = editable && isEditable(item)
  const done = item.status === 'Served' || item.status === 'Cancelled'
  const sides = sidesOf(order, item)
  const status = dishStatus(order, item)
  const ready = status === 'Ready'
  const missing = missingParts(order, item)

  return (
    <div className={cn('py-2.5', ready && cn('-mx-2 rounded-md border px-2', STATUS_TONE_CLASSES.attention.surface))}>
      <div className="flex items-start gap-2.5">
        <span className={cn('w-7 shrink-0 text-sm font-semibold tabular-nums', done && 'text-muted-foreground')}>
          {item.quantity}×
        </span>
        <div className="min-w-0 flex-1">
          <p
            className={cn(
              'flex items-center gap-1.5 text-sm leading-snug font-medium',
              done && 'text-muted-foreground',
              item.status === 'Cancelled' && 'line-through',
            )}
          >
            <span className="min-w-0 break-words">{item.name}</span>
          </p>
          <p className="mt-0.5 text-[13px] text-muted-foreground">
            <span className="text-xs">
              <span className="sr-only">Station: </span>
              {item.stationName}
            </span>
            {item.seatNumber !== null && (
              <>
                <span aria-hidden="true"> · </span>
                <span className="font-medium text-foreground/80">Seat {item.seatNumber}</span>
              </>
            )}
            {item.notes && (
              <>
                <span aria-hidden="true"> · </span>
                <span>{item.notes}</span>
              </>
            )}
          </p>
          <AllergenBadges allergens={item.allergens} className="mt-1.5" />
          {item.options.length + sides.length > 0 && (
            <ul className={cn('mt-1 space-y-0.5 text-[13px]', done ? 'text-muted-foreground' : 'text-foreground/85')}>
              {item.options.map((option) => (
                <OptionLine key={option.optionId} name={option.name} surcharge={option.surcharge} allergens={option.allergens} />
              ))}
              {sides.map((side) => (
                <OptionLine key={side.id} name={side.name} surcharge={side.unitPrice} allergens={side.allergens} station={side.stationName} />
              ))}
            </ul>
          )}
          {missing.length > 0 && (
            <p className="mt-1 text-[13px] font-medium text-status-active">Waiting for {missing.map((i) => i.name).join(', ')}</p>
          )}
        </div>
        {editable && canUndoServe(item) && (
          <LineIconButton label={`Undo serving ${item.name}`} onClick={onUndoServe} disabled={pending}>
            {icon('undo-serve', <Undo2 aria-hidden="true" />)}
          </LineIconButton>
        )}
        <div className="flex shrink-0 flex-col items-end gap-1">
          <ItemStatusChip status={status} />
          <span className={cn('text-[13px] tabular-nums', done ? 'text-muted-foreground' : 'text-foreground/85')}>
            {formatPrice(dishTotal(order, item))}
          </span>
          {item.paymentId !== null && <span className="text-xs text-muted-foreground">Paid</span>}
        </div>
      </div>

      {editable && !done && (
        <div className="mt-2 flex flex-wrap items-center gap-1.5 md:pl-9.5">
          {draft && (
            <>
              <QuantityStepper label={`Quantity of ${item.name}`} value={item.quantity} onChange={onQuantity} />
              <LineIconButton label={`Remove ${item.name}`} onClick={onRemove} destructive>
                <Trash2 aria-hidden="true" />
              </LineIconButton>
              <Button size="sm" variant="outline" className="ml-auto" onClick={onEdit}>
                <Pencil aria-hidden="true" />
                Change
                <span className="sr-only"> {item.name}</span>
              </Button>
            </>
          )}
          {canServe(item) && (
            <Button
              size="sm"
              variant={ready ? 'default' : 'outline'}
              onClick={onServe}
              disabled={pending}
              aria-busy={busyAction === 'serve'}
            >
              {icon('serve', <HandPlatter aria-hidden="true" />)}
              Serve
            </Button>
          )}
          {permissions.canProduce && canStart(item) && (
            <Button size="sm" variant="outline" onClick={onStart} disabled={pending} aria-busy={busyAction === 'start'}>
              {icon('start', <Play aria-hidden="true" />)}
              Start
            </Button>
          )}
          {permissions.canProduce && [item, ...sides].some(canMarkReady) && (
            <Button size="sm" variant="outline" onClick={onReady} disabled={pending} aria-busy={busyAction === 'ready'}>
              {icon('ready', <ChefHat aria-hidden="true" />)}
              Mark ready
            </Button>
          )}
          {permissions.canProduce && canUndoReady(item) && (
            <Button size="sm" variant="outline" onClick={onUndoReady} disabled={pending} aria-busy={busyAction === 'undo-ready'}>
              {icon('undo-ready', <Undo2 aria-hidden="true" />)}
              Undo ready
            </Button>
          )}
          {canCancelItem(item) && (
            <Button
              size="sm"
              variant="ghost"
              className="ml-auto text-muted-foreground hover:text-destructive"
              onClick={onCancel}
              disabled={pending}
            >
              <X aria-hidden="true" />
              Cancel item
            </Button>
          )}
        </div>
      )}
    </div>
  )
}

interface OptionLineProps {
  name: string
  surcharge: number
  allergens: Allergen[]
  /** Set on a prepared side. */
  station?: string
}

function OptionLine({ name, surcharge, allergens, station }: OptionLineProps) {
  return (
    <li className="flex flex-wrap items-center gap-x-1.5">
      <span>
        <span aria-hidden="true">+ </span>
        {name}
        {station && <span className="text-muted-foreground"> ({station})</span>}
        {surcharge > 0 && <span className="text-muted-foreground tabular-nums"> {formatPrice(surcharge)}</span>}
      </span>
      <AllergenBadges allergens={allergens} />
    </li>
  )
}

function LineIconButton({
  label,
  onClick,
  destructive = false,
  disabled = false,
  children,
}: {
  label: string
  onClick: () => void
  destructive?: boolean
  disabled?: boolean
  children: ReactNode
}) {
  return (
    <Tooltip>
      <TooltipTrigger asChild>
        <Button
          variant="ghost"
          size="icon"
          className={cn('text-muted-foreground', destructive && 'hover:bg-destructive/10 hover:text-destructive')}
          onClick={onClick}
          disabled={disabled}
          aria-label={label}
        >
          {children}
        </Button>
      </TooltipTrigger>
      <TooltipContent>{label}</TooltipContent>
    </Tooltip>
  )
}
