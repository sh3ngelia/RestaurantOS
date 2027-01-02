import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ArrowLeft, Ban, CircleAlert, CircleCheck, CreditCard, Lock, ReceiptText, RefreshCw, X } from 'lucide-react'
import { toast } from 'sonner'

import { ApiError, getErrorMessage } from '@/api/errors'
import { ConfirmDialog } from '@/components/ConfirmDialog'
import { EmptyState } from '@/components/EmptyState'
import { PageHeader } from '@/components/PageHeader'
import { StatusChip } from '@/components/StatusChip'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { usePhone } from '@/hooks/useMediaQuery'
import { useNow } from '@/hooks/useNow'
import { formatElapsed, formatTime } from '@/lib/dates'
import { segmentClass, segmentGroupClass } from '@/lib/controls'
import { formatPrice } from '@/lib/format'
import { cn } from '@/lib/utils'
import { asksForChoice } from '@/features/menu/options'
import { useRealtime } from '@/realtime/useRealtime'
import { ItemSheet, type SheetTarget } from './components/ItemSheet'
import { MenuBrowser } from './components/MenuBrowser'
import { PaymentDialog } from './components/PaymentDialog'
import { PhoneOrderBar, PhoneOrderHeader } from './components/PhoneOrder'
import { Ticket } from './components/Ticket'
import { UnsentItemsDialog } from './components/UnsentItemsDialog'
import { VoidOrderDialog } from './components/VoidOrderDialog'
import { notifyOrderError, useOrder, useOrderAction, usePendingQuickAdds, useQuickAdd } from './hooks'
import { sendLabel } from './courses'
import { useOrderPermissions } from './permissions'
import {
  canCancelOrder,
  canPay,
  canVoidOrder,
  closeBlocker,
  draftItems,
  isEditable,
  isOpen,
  summarizeOrder,
  unsentItems,
} from './rules'
import { useUnsentItemsGuard } from './useUnsentItemsGuard'

type Pane = 'menu' | 'ticket'

/**
 * The waiter's order screen: menu on the left, the live ticket on the right. On a phone they are two
 * tabs, a tap adds a dish that needs no choice, and the next step sits in a bar at the bottom.
 */
export function OrderPage() {
  const { orderId } = useParams()
  const navigate = useNavigate()
  const now = useNow(30_000)
  const permissions = useOrderPermissions()
  const query = useOrder(orderId)
  const order = query.data
  const { acknowledgeReady } = useRealtime()
  // Opening the order counts as having seen its "just ready" highlight on the overview.
  useEffect(() => {
    if (orderId) acknowledgeReady(orderId)
  }, [orderId, acknowledgeReady])
  useDocumentTitle(order?.tableNumber ? `Table ${order.tableNumber}` : 'Order')

  const phone = usePhone()
  const orderAction = useOrderAction()
  const [sheet, setSheet] = useState<{ open: boolean; target: SheetTarget | null; pickId: number }>({
    open: false,
    target: null,
    pickId: 0,
  })
  const quickAdd = useQuickAdd(orderId ?? '')
  const pendingAdds = usePendingQuickAdds(orderId ?? '')
  const unsentByDish = useMemo(() => {
    const counts = new Map<string, number>()
    const add = (dishId: string, quantity: number) => counts.set(dishId, (counts.get(dishId) ?? 0) + quantity)
    if (order) draftItems(order).forEach((line) => add(line.menuItemId, line.quantity))
    pendingAdds.forEach((dishId) => add(dishId, 1))
    return counts
  }, [order, pendingAdds])
  const [cancelOpen, setCancelOpen] = useState(false)
  const [voidOpen, setVoidOpen] = useState(false)
  const [payOpen, setPayOpen] = useState(false)
  const [pane, setPane] = useState<Pane>('menu')

  // Leaving with unsent items asks first (see UnsentItemsDialog).
  const unsentCount = order && isOpen(order) ? unsentItems(order) : 0
  const unsentGuard = useUnsentItemsGuard(unsentCount)
  const [sending, setSending] = useState(false)

  if (query.isPending) {
    return (
      <div className="space-y-5" role="status" aria-label="Loading the order">
        <Skeleton className="h-10 w-56" />
        <div className="grid gap-4 md:grid-cols-[minmax(0,1fr)_22rem]">
          <Skeleton className="h-96 rounded-md" />
          <Skeleton className="h-96 rounded-md" />
        </div>
      </div>
    )
  }

  if (query.isError || !order) {
    const missing = query.error instanceof ApiError && query.error.status === 404
    return (
      <EmptyState
        icon={CircleAlert}
        title={missing ? 'Order not found' : 'Couldn’t load the order'}
        description={missing ? 'It may have been cancelled or closed elsewhere.' : getErrorMessage(query.error)}
        action={
          <>
            <Button asChild variant="outline">
              <Link to="/m/orders">
                <ArrowLeft aria-hidden="true" />
                All orders
              </Link>
            </Button>
            {!missing && (
              <Button variant="outline" onClick={() => void query.refetch()}>
                <RefreshCw aria-hidden="true" />
                Try again
              </Button>
            )}
          </>
        }
      />
    )
  }

  const open = isOpen(order)
  const blocker = closeBlocker(order)
  const { ready } = summarizeOrder(order)

  function openSheet(target: SheetTarget) {
    setSheet((s) => ({ open: true, target, pickId: s.pickId + 1 }))
  }

  function editLastAdded(dishId: string) {
    const line = order?.items.findLast((i) => i.menuItemId === dishId && isEditable(i))
    if (line) openSheet({ line })
  }

  function showPane(next: Pane) {
    setPane(next)
    window.scrollTo({ top: 0 })
  }

  function closeOrder() {
    if (!order || blocker) return
    orderAction.mutate(
      { order, action: { type: 'close' } },
      {
        onSuccess: (closed) => {
          toast.success(`Order #${closed.orderNumber} closed`, {
            description: `Table ${closed.tableNumber} · ${formatPrice(closed.totalAmount)}`,
            action: { label: 'Receipt', onClick: () => navigate(`/m/orders/${closed.id}/receipt`) },
          })
          unsentGuard.allowNextNavigation()
          navigate('/m/orders')
        },
        onError: (error) => notifyOrderError(error, "Couldn't close the order"),
      },
    )
  }

  async function cancelOrder() {
    if (!order) return
    try {
      const cancelled = await orderAction.mutateAsync({ order, action: { type: 'cancel' } })
      toast.success(`Order #${cancelled.orderNumber} cancelled`)
      // The unsent items went with the order; don't ask about them on the way out.
      unsentGuard.allowNextNavigation()
      navigate('/m/orders')
    } catch (error) {
      notifyOrderError(error, "Couldn't cancel the order")
      throw error
    }
  }

  async function voidOrder(reason: string) {
    if (!order) return
    try {
      const voided = await orderAction.mutateAsync({ order, action: { type: 'void', reason } })
      toast.success(`Order #${voided.orderNumber} voided`)
      unsentGuard.allowNextNavigation()
      navigate('/m/orders')
    } catch (error) {
      notifyOrderError(error, "Couldn't void the order")
      throw error
    }
  }

  async function send(onSent?: () => void) {
    if (!order) return
    const count = unsentCount
    setSending(true)
    try {
      await orderAction.mutateAsync({ order, action: { type: 'send' } })
      toast.success(`${count} ${count === 1 ? 'item' : 'items'} sent`)
      onSent?.()
    } catch (error) {
      // When leaving, the dialog stays open, so the waiter can retry or choose another way out.
      notifyOrderError(error, "Couldn't send the round")
    } finally {
      setSending(false)
    }
  }

  return (
    <div className={cn('max-md:space-y-3 md:space-y-4', phone && open && 'pb-16')}>
      {phone ? (
        <PhoneOrderHeader
          order={order}
          now={now}
          permissions={permissions}
          onPay={() => setPayOpen(true)}
          onCancel={() => setCancelOpen(true)}
          onVoid={() => setVoidOpen(true)}
        />
      ) : (
        <>
          <Button asChild variant="ghost" size="sm" className="-ml-3 text-muted-foreground">
            <Link to="/m/orders">
              <ArrowLeft aria-hidden="true" />
              All orders
            </Link>
          </Button>

          <PageHeader
            title={order.tableNumber !== null ? `Table ${order.tableNumber}` : 'Order'}
            description={
              <>
                Order #{order.orderNumber} · opened {formatTime(new Date(order.createdAt))}
                {open && ` · ${formatElapsed(order.createdAt, now)}`}
              </>
            }
            actions={
              <>
                {order.items.length > 0 && (
                  <Button asChild variant="outline">
                    <Link to={`/m/orders/${order.id}/receipt`}>
                      <ReceiptText aria-hidden="true" />
                      Receipt
                    </Link>
                  </Button>
                )}
                {open && (
                  <>
                    {canCancelOrder(order) && (
                      <Button variant="outline" onClick={() => setCancelOpen(true)}>
                        <X aria-hidden="true" />
                        Cancel order
                      </Button>
                    )}
                    {permissions.canVoid && canVoidOrder(order) && (
                      <Button variant="outline" onClick={() => setVoidOpen(true)}>
                        <Ban aria-hidden="true" />
                        Void order
                      </Button>
                    )}
                    {blocker ? (
                      <Tooltip>
                        <TooltipTrigger asChild>
                          {/* A disabled button can't show a tooltip, so the wrapper takes focus and hover. */}
                          <span tabIndex={0} className="rounded-md outline-none focus-visible:ring-2 focus-visible:ring-ring">
                            <Button disabled aria-describedby="close-blocker" className="pointer-events-none">
                              <Lock aria-hidden="true" />
                              Close order
                            </Button>
                          </span>
                        </TooltipTrigger>
                        <TooltipContent className="max-w-60">{blocker}</TooltipContent>
                      </Tooltip>
                    ) : (
                      <Button onClick={closeOrder} disabled={orderAction.isPending}>
                        <CircleCheck aria-hidden="true" />
                        Close order
                      </Button>
                    )}
                    {blocker && (
                      <span id="close-blocker" className="sr-only">
                        {blocker}
                      </span>
                    )}
                    {permissions.canTakeOrders && canPay(order) && (
                      <Button onClick={() => setPayOpen(true)}>
                        <CreditCard aria-hidden="true" />
                        Pay
                      </Button>
                    )}
                  </>
                )}
              </>
            }
          />
        </>
      )}

      {!open && (
        <p className="flex items-center gap-2 rounded-md border border-border bg-card px-3 py-2.5 text-sm text-muted-foreground">
          <Lock className="size-4" aria-hidden="true" />
          This order is {order.status === 'Closed' ? 'closed' : 'cancelled'}. The ticket is read-only.
        </p>
      )}

      {phone && open && (
        // The menu's search and categories stick right below this, so its height is fixed.
        <div className="sticky top-[calc(3.5rem+env(safe-area-inset-top))] z-20 -mx-4 flex h-14 items-center bg-background px-4">
          <div role="group" aria-label="Show" className={cn(segmentGroupClass, 'w-full grid-cols-2')}>
            {(['menu', 'ticket'] as const).map((value) => (
              <button
                key={value}
                type="button"
                aria-pressed={pane === value}
                onClick={() => showPane(value)}
                className={segmentClass(pane === value, 'inline-flex items-center justify-center gap-1.5')}
              >
                {value === 'menu' ? 'Menu' : 'Order'}
                {value === 'ticket' && (unsentCount > 0 || ready > 0) && (
                  <StatusChip tone={ready ? 'attention' : 'warning'}>{ready ? `${ready} ready` : `${unsentCount} new`}</StatusChip>
                )}
              </button>
            ))}
          </div>
        </div>
      )}

      <div className={cn('gap-4', open ? 'md:grid md:grid-cols-[minmax(0,1fr)_22rem] lg:grid-cols-[minmax(0,1fr)_26rem]' : 'mx-auto max-w-xl')}>
        {open && (
          // Hidden rather than removed, so the search and the category survive a look at the order.
          <div className={cn(phone && pane !== 'menu' && 'hidden')}>
            <MenuBrowser
              onPick={(dish) => (phone && !asksForChoice(dish) ? quickAdd.mutate(dish) : openSheet({ dish }))}
              quick={phone ? { unsent: unsentByDish, onEdit: (dish) => editLastAdded(dish.id) } : undefined}
            />
          </div>
        )}
        <Ticket
          order={order}
          now={now}
          permissions={permissions}
          onEdit={(line) => openSheet({ line })}
          className={cn(
            'md:sticky md:top-[4.5rem] md:max-h-[calc(100dvh-5.5rem)]',
            phone && open && pane !== 'ticket' && 'hidden',
          )}
        />
      </div>

      {phone && open && (
        <PhoneOrderBar
          order={order}
          sending={sending}
          closing={orderAction.isPending}
          onSend={() => void send()}
          onPay={() => setPayOpen(true)}
          onClose={closeOrder}
          onShowOrder={() => showPane('ticket')}
        />
      )}

      <ItemSheet
        order={order}
        target={sheet.target}
        pickId={sheet.pickId}
        open={sheet.open}
        onOpenChange={(next) => setSheet((s) => ({ ...s, open: next }))}
        onRemove={(line) =>
          orderAction.mutate(
            { order, action: { type: 'remove', itemId: line.id } },
            { onError: (error) => notifyOrderError(error, `Couldn't remove ${line.name}`) },
          )
        }
      />
      <ConfirmDialog
        open={cancelOpen}
        onOpenChange={setCancelOpen}
        title={`Cancel order #${order.orderNumber}?`}
        description="Nothing has been sent to the kitchen or bar yet, so the whole ticket is discarded."
        confirmLabel="Cancel order"
        onConfirm={cancelOrder}
      />
      {permissions.canTakeOrders && <PaymentDialog open={payOpen} onOpenChange={setPayOpen} order={order} />}
      <VoidOrderDialog open={voidOpen} onOpenChange={setVoidOpen} orderNumber={order.orderNumber} onConfirm={voidOrder} />
      <UnsentItemsDialog
        open={unsentGuard.blocked}
        count={unsentCount}
        sendLabel={sendLabel(order)}
        sending={sending}
        onSend={() => void send(unsentGuard.proceed)}
        onLeave={unsentGuard.proceed}
        onStay={unsentGuard.stay}
      />
    </div>
  )
}
