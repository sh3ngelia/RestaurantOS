import { Check, CheckCheck, Circle, Contrast, Pause, X, type LucideIcon } from 'lucide-react'

import type { OrderItemStatus } from '@/api/orders'
import { cn } from '@/lib/utils'
import { KITCHEN_STATUS_LABELS } from '../rules'

/** A shape of its own for each status, so it reads without its colour: empty, half full, ticked, two bars. */
const MARKERS: Partial<Record<OrderItemStatus, { icon: LucideIcon; className: string }>> = {
  Held: { icon: Pause, className: 'fill-current text-muted-foreground' },
  Pending: { icon: Circle, className: 'text-foreground' },
  InProgress: { icon: Contrast, className: 'text-status-active [&>path]:fill-current' },
  Ready: { icon: Check, className: 'rounded-full bg-status-attention p-0.5 text-primary-foreground' },
  Served: { icon: CheckCheck, className: 'text-muted-foreground' },
  Cancelled: { icon: X, className: 'text-muted-foreground' },
}

export function StatusMarker({ status, className }: { status: OrderItemStatus; className?: string }) {
  const marker = MARKERS[status]
  if (!marker) return null
  return (
    <>
      <marker.icon strokeWidth={2.75} className={cn('size-5 shrink-0', marker.className, className)} aria-hidden="true" />
      <span className="sr-only">{KITCHEN_STATUS_LABELS[status]}:</span>
    </>
  )
}
