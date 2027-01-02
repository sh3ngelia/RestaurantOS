import { Fragment, type ReactNode } from 'react'
import { ArrowLeft, Ban, CircleCheck, CreditCard, EllipsisVertical, LoaderCircle, ReceiptText, Send, X } from 'lucide-react'
import { Link, useNavigate } from 'react-router'

import type { Order } from '@/api/orders'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { formatElapsed } from '@/lib/dates'
import { formatPrice } from '@/lib/format'
import { sendPreview } from '../courses'
import type { OrderPermissions } from '../permissions'
import { canCancelOrder, canPay, canVoidOrder, closeBlocker, isOpen, nextStep, unsentItems } from '../rules'

interface PhoneOrderHeaderProps {
  order: Order
  now: Date
  permissions: OrderPermissions
  onPay: () => void
  onCancel: () => void
  onVoid: () => void
}

/** The order page's title on a phone, with everything but the next step behind one button. */
export function PhoneOrderHeader({ order, now, permissions, onPay, onCancel, onVoid }: PhoneOrderHeaderProps) {
  const navigate = useNavigate()
  const open = isOpen(order)
  const payLater = permissions.canTakeOrders && canPay(order) && nextStep(order) !== 'pay'
  const hasActions = order.items.length > 0 || (open && canCancelOrder(order))

  return (
    <header className="flex items-center gap-1">
      <Button asChild variant="ghost" size="icon" className="-ml-3">
        <Link to="/m/orders" aria-label="All orders">
          <ArrowLeft className="size-5" aria-hidden="true" />
        </Link>
      </Button>
      <div className="min-w-0 flex-1">
        <h1 className="text-lg leading-tight font-semibold">{order.tableNumber !== null ? `Table ${order.tableNumber}` : 'Order'}</h1>
        <p className="text-[13px] text-muted-foreground tabular-nums">
          #{order.orderNumber}
          {open && ` · ${formatElapsed(order.createdAt, now)}`}
        </p>
      </div>
      {hasActions && (
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="outline" size="icon" aria-label="Order actions">
              <EllipsisVertical className="size-5" aria-hidden="true" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="w-52">
            {order.items.length > 0 && (
              <DropdownMenuItem onSelect={() => void navigate(`/m/orders/${order.id}/receipt`)}>
                <ReceiptText aria-hidden="true" />
                Receipt
              </DropdownMenuItem>
            )}
            {payLater && (
              <DropdownMenuItem onSelect={onPay}>
                <CreditCard aria-hidden="true" />
                Pay
              </DropdownMenuItem>
            )}
            {open && canCancelOrder(order) && (
              <DropdownMenuItem variant="destructive" onSelect={onCancel}>
                <X aria-hidden="true" />
                Cancel order
              </DropdownMenuItem>
            )}
            {permissions.canVoid && canVoidOrder(order) && (
              <DropdownMenuItem variant="destructive" onSelect={onVoid}>
                <Ban aria-hidden="true" />
                Void order
              </DropdownMenuItem>
            )}
          </DropdownMenuContent>
        </DropdownMenu>
      )}
    </header>
  )
}

interface PhoneOrderBarProps {
  order: Order
  sending: boolean
  closing: boolean
  onSend: () => void
  onPay: () => void
  onClose: () => void
  /** The total opens the order, from the menu. */
  onShowOrder: () => void
}

/** The bar at the bottom of the order page on a phone: the total and the one thing to do next. */
export function PhoneOrderBar({ order, sending, closing, onSend, onPay, onClose, onShowOrder }: PhoneOrderBarProps) {
  const unsent = unsentItems(order)
  const step = nextStep(order)
  const blocker = step === 'close' ? closeBlocker(order) : null
  const send = sendPreview(order)

  let note: ReactNode
  if (unsent > 0) note = <span className="font-medium text-status-attention">{unsent} not sent</span>
  else if (blocker) note = blocker
  else if (order.paidAmount > 0 && order.balance > 0) note = `${formatPrice(order.balance)} still open`
  else note = order.items.length > 0 ? 'Everything sent' : 'Nothing ordered yet'

  return (
    <div
      role="region"
      aria-label="Next step"
      className="fixed inset-x-0 bottom-0 z-30 flex items-center gap-3 border-t border-border-strong bg-background px-4 pt-2 pb-[max(0.5rem,env(safe-area-inset-bottom))]"
    >
      <button
        type="button"
        onClick={onShowOrder}
        className="flex min-h-12 min-w-0 flex-1 flex-col justify-center rounded-md text-left outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        <span className="text-lg leading-tight font-semibold tabular-nums">
          <span className="sr-only">Total </span>
          {formatPrice(order.totalAmount)}
        </span>
        <span className="text-xs leading-tight text-muted-foreground" aria-live="polite">
          {note}
        </span>
      </button>

      {step === 'send' && (
        <BarButton onClick={onSend} disabled={unsent === 0} busy={sending} icon={<Send aria-hidden="true" />}>
          {unsent > 0 ? (
            <span className="min-w-0 leading-tight">
              {send.action}
              {send.parts.length > 0 && (
                <>
                  <span className="sr-only">: </span>
                  <span className="block text-xs font-medium whitespace-normal">
                    {send.parts.map((part, index) => (
                      <Fragment key={part}>
                        {index > 0 && ', '}
                        <span className="whitespace-nowrap">{part}</span>
                      </Fragment>
                    ))}
                  </span>
                </>
              )}
            </span>
          ) : (
            'Send'
          )}
        </BarButton>
      )}
      {step === 'pay' && (
        <BarButton onClick={onPay} icon={<CreditCard aria-hidden="true" />}>
          Pay
        </BarButton>
      )}
      {step === 'close' && (
        <BarButton onClick={onClose} disabled={blocker !== null} busy={closing} icon={<CircleCheck aria-hidden="true" />}>
          Close order
        </BarButton>
      )}
    </div>
  )
}

interface BarButtonProps {
  onClick: () => void
  disabled?: boolean
  busy?: boolean
  icon: ReactNode
  children: ReactNode
}

function BarButton({ onClick, disabled = false, busy = false, icon, children }: BarButtonProps) {
  return (
    <Button className="h-auto min-h-12 max-w-[60%] min-w-40 py-1 text-base" onClick={onClick} disabled={disabled || busy} aria-busy={busy}>
      {busy ? <LoaderCircle className="animate-spin" aria-hidden="true" /> : icon}
      {children}
    </Button>
  )
}
