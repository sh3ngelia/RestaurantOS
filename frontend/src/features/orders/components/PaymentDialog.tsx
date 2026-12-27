import { useId, useState, type FormEvent } from 'react'
import { Banknote, CreditCard, LoaderCircle } from 'lucide-react'
import { toast } from 'sonner'

import type { Order, PaymentInput, PaymentMethod } from '@/api/orders'
import { FormField } from '@/components/FormField'
import { QuantityStepper } from '@/components/QuantityStepper'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { segmentClass, segmentGroupClass } from '@/lib/controls'
import { formatPrice, parsePrice, priceInputValue } from '@/lib/format'
import { fieldDescribedBy } from '@/lib/forms'
import { cn } from '@/lib/utils'
import { notifyOrderError, usePay } from '../hooks'
import { dishTotal, optionNames } from '../options'
import {
  PAYMENT_MODES,
  cashSuggestions,
  changeFor,
  percentTip,
  roundUpTip,
  splitEqually,
  sumAmounts,
  tipToReach,
  unpaidItems,
  type PaymentMode,
} from '../payment'

const METHODS: readonly { value: PaymentMethod; icon: typeof CreditCard }[] = [
  { value: 'Card', icon: CreditCard },
  { value: 'Cash', icon: Banknote },
]

const TIP_OPTIONS: readonly { label: string; tip: (amount: number) => number }[] = [
  { label: 'Round up', tip: roundUpTip },
  { label: '5%', tip: (amount) => percentTip(amount, 5) },
  { label: '10%', tip: (amount) => percentTip(amount, 10) },
]

// The tip control used last wins. A preset or a total keeps following the amount if the amount changes.
type TipChoice = { from: 'tip' | 'total'; text: string } | { from: 'preset'; label: string }

const NO_TIP: TipChoice = { from: 'tip', text: '' }

/** undefined when no tip was chosen, null when what was typed is not a valid tip. */
function tipFor(choice: TipChoice, amount: number | null): number | null | undefined {
  const payable = amount !== null && amount > 0 ? amount : null
  if (choice.from === 'preset') {
    const option = TIP_OPTIONS.find((o) => o.label === choice.label)
    return option && payable !== null ? option.tip(payable) : undefined
  }
  if (!choice.text.trim()) return undefined
  const value = parsePrice(choice.text)
  if (choice.from === 'tip' || value === null) return value
  if (payable === null) return undefined
  return value >= payable ? tipToReach(value, payable) : null
}

interface PaymentDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  order: Order
}

/** Takes one payment at the table: the whole bill, chosen items, an equal part or any amount. */
export function PaymentDialog({ open, onOpenChange, order }: PaymentDialogProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent closeLabel="Close payment" className="max-w-md">
        <PaymentForm order={order} onDone={() => onOpenChange(false)} />
      </DialogContent>
    </Dialog>
  )
}

function PaymentForm({ order, onDone }: { order: Order; onDone: () => void }) {
  const baseId = useId()
  const id = (field: string) => `${baseId}-${field}`
  const pay = usePay()
  const [mode, setMode] = useState<PaymentMode>('full')
  const [method, setMethod] = useState<PaymentMethod>('Card')
  const [selected, setSelected] = useState<ReadonlySet<string>>(() => new Set())
  const [guests, setGuests] = useState(2)
  // Fixed when the first part is paid, so every part comes from the same bill.
  const [split, setSplit] = useState<{ base: number; paid: number } | null>(null)
  const [customText, setCustomText] = useState('')
  const [tipChoice, setTipChoice] = useState<TipChoice>(NO_TIP)
  const [givenText, setGivenText] = useState('')
  const [submitted, setSubmitted] = useState(false)

  const unpaid = unpaidItems(order)
  const parts = splitEqually(split?.base ?? order.balance, guests)
  const partIndex = split?.paid ?? 0

  let amount: number | null
  switch (mode) {
    case 'full':
      amount = order.balance
      break
    case 'items':
      amount = sumAmounts(unpaid.filter((i) => selected.has(i.id)).map((i) => dishTotal(order, i)))
      break
    case 'equal':
      // The last part settles whatever is left, also if someone paid in between.
      amount = partIndex >= guests - 1 ? order.balance : Math.min(parts[partIndex] ?? 0, order.balance)
      break
    case 'custom':
      amount = parsePrice(customText)
      break
  }
  const chosenTip = tipFor(tipChoice, amount)
  const tip = chosenTip === undefined ? 0 : chosenTip
  const given = method === 'Cash' && givenText.trim() ? parsePrice(givenText) : null
  const due = sumAmounts([amount ?? 0, tip ?? 0])
  const change = given !== null && amount !== null && tip !== null && given >= due ? changeFor(given, amount, tip) : null

  const tipValue = tipChoice.from === 'tip' ? tipChoice.text : chosenTip == null ? '' : priceInputValue(chosenTip)
  const totalValue =
    tipChoice.from === 'total'
      ? tipChoice.text
      : chosenTip == null || amount === null
        ? ''
        : priceInputValue(sumAmounts([amount, chosenTip]))

  const amountError =
    mode === 'items' && selected.size === 0
      ? 'Choose at least one item.'
      : amount === null || amount <= 0
        ? 'Enter an amount above 0.'
        : amount > order.balance
          ? `That is more than the ${formatPrice(order.balance)} still open.`
          : undefined
  const tipError = tipChoice.from === 'tip' && chosenTip === null ? 'Enter a tip of 0 or more.' : undefined
  const totalError =
    tipChoice.from !== 'total' || chosenTip !== null
      ? undefined
      : parsePrice(tipChoice.text) === null
        ? 'Enter the total the guest pays.'
        : `The total can't be below the amount of ${formatPrice(amount ?? 0)}.`
  const givenError =
    method === 'Cash' && givenText.trim() && (given === null || given < due) ? `Given must cover ${formatPrice(due)}.` : undefined
  const show = (error: string | undefined) => (submitted ? error : undefined)

  function toggleItem(itemId: string) {
    setSelected((current) => {
      const next = new Set(current)
      if (next.has(itemId)) next.delete(itemId)
      else next.add(itemId)
      return next
    })
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pay.isPending) return
    setSubmitted(true)
    if (amountError || tipError || totalError || givenError || amount === null || tip === null) return

    const paidAmount = amount
    const paidTip = tip
    const input: PaymentInput = {
      amount: mode === 'items' ? null : paidAmount,
      itemIds: mode === 'items' ? [...selected] : null,
      method,
      tip: paidTip,
      amountTendered: method === 'Cash' ? given : null,
    }

    pay.mutate(
      { orderId: order.id, input },
      {
        onSuccess: (updated) => {
          const details = [paidTip > 0 && `Tip ${formatPrice(paidTip)}`, change !== null && `Change ${formatPrice(change)}`]
          toast.success(`${formatPrice(paidAmount)} paid by ${method.toLowerCase()}`, {
            description: details.filter(Boolean).join(' · ') || undefined,
          })
          if (mode === 'equal' && updated.balance > 0 && partIndex + 1 < guests) {
            setSplit({ base: split?.base ?? order.balance, paid: partIndex + 1 })
            setTipChoice(NO_TIP)
            setGivenText('')
            setSubmitted(false)
            return
          }
          onDone()
        },
        onError: (error) => notifyOrderError(error, "Couldn't take the payment"),
      },
    )
  }

  return (
    <form noValidate onSubmit={handleSubmit} className="grid gap-4" aria-busy={pay.isPending}>
      <DialogHeader>
        <DialogTitle>Take payment</DialogTitle>
        <DialogDescription>
          {order.tableNumber !== null && `Table ${order.tableNumber} · `}Order #{order.orderNumber} ·{' '}
          <span className="font-medium text-foreground">{formatPrice(order.balance)} open</span>
        </DialogDescription>
      </DialogHeader>

      <div role="group" aria-label="How the guests pay" className={cn(segmentGroupClass, 'grid-cols-2 sm:grid-cols-4')}>
        {PAYMENT_MODES.map((option) => (
          <button
            key={option.value}
            type="button"
            aria-pressed={mode === option.value}
            onClick={() => {
              setMode(option.value)
              setSubmitted(false)
            }}
            className={segmentClass(mode === option.value, 'px-2')}
          >
            {option.label}
          </button>
        ))}
      </div>

      {mode === 'full' && <p className="text-sm text-muted-foreground">The guest pays everything still open on the bill.</p>}

      {mode === 'items' && (
        <fieldset className="space-y-1.5">
          <legend className="mb-1.5 text-sm font-medium">Items this guest pays for</legend>
          {unpaid.length === 0 ? (
            <p className="text-sm text-muted-foreground">Every item has been paid for by item already.</p>
          ) : (
            <ul className="divide-y divide-border rounded-md border border-border md:max-h-56 md:overflow-y-auto">
              {unpaid.map((item) => (
                <li key={item.id}>
                  <label className="touch-target flex cursor-pointer items-center gap-3 px-3 py-2 text-sm hover:bg-accent">
                    <input
                      type="checkbox"
                      className="size-4 shrink-0 accent-foreground"
                      checked={selected.has(item.id)}
                      onChange={() => toggleItem(item.id)}
                    />
                    <span className="w-7 shrink-0 font-medium tabular-nums">{item.quantity}×</span>
                    <span className="min-w-0 flex-1">
                      <span className="block truncate touch:whitespace-normal">{item.name}</span>
                      <span className="block text-xs text-muted-foreground">{optionNames(order, item)}</span>
                    </span>
                    <span className="tabular-nums">{formatPrice(dishTotal(order, item))}</span>
                  </label>
                </li>
              ))}
            </ul>
          )}
          {show(amountError) && <p className="text-[13px] text-destructive">{amountError}</p>}
        </fieldset>
      )}

      {mode === 'equal' && (
        <div className="space-y-3">
          <div className="flex items-center justify-between gap-3">
            <span className="text-sm font-medium">Guests</span>
            <QuantityStepper label="Number of guests" value={guests} min={2} max={20} onChange={setGuests} disabled={split !== null} />
          </div>
          <ol className="grid grid-cols-2 gap-1.5 sm:grid-cols-3">
            {parts.map((part, index) => (
              <li
                key={index}
                className={cn(
                  'flex flex-wrap items-baseline justify-between gap-x-2 rounded-sm border px-2 py-1.5 text-sm',
                  index < partIndex && 'border-border text-muted-foreground line-through',
                  index === partIndex && 'border-foreground font-medium',
                  index > partIndex && 'border-border',
                )}
              >
                <span className="whitespace-nowrap">
                  Guest {index + 1}
                  {index < partIndex && <span className="sr-only"> paid</span>}
                </span>
                <span className="tabular-nums">{formatPrice(part)}</span>
              </li>
            ))}
          </ol>
          {split && (
            <p className="text-xs text-muted-foreground">
              Part {partIndex + 1} of {guests}.{' '}
              <button type="button" className="underline underline-offset-2 hover:text-foreground" onClick={() => setSplit(null)}>
                Split what is left again
              </button>
            </p>
          )}
        </div>
      )}

      {mode === 'custom' && (
        <FormField id={id('amount')} label="Amount" error={show(amountError)} className="max-w-48">
          <Input
            id={id('amount')}
            inputMode="decimal"
            autoComplete="off"
            value={customText}
            placeholder={priceInputValue(order.balance)}
            onChange={(e) => setCustomText(e.target.value)}
            className="tabular-nums"
            aria-invalid={!!show(amountError)}
            aria-describedby={fieldDescribedBy(id('amount'), { error: show(amountError) })}
          />
        </FormField>
      )}

      {mode !== 'custom' && (
        <div className="flex items-baseline justify-between border-t border-border pt-3">
          <span className="text-sm text-muted-foreground">Amount</span>
          <span className="text-lg font-semibold tabular-nums">{formatPrice(amount ?? 0)}</span>
        </div>
      )}

      <div className="space-y-1.5">
        <p className="text-sm font-medium">Method</p>
        <div role="group" aria-label="Payment method" className={cn(segmentGroupClass, 'grid-cols-2')}>
          {METHODS.map(({ value, icon: Icon }) => (
            <button
              key={value}
              type="button"
              aria-pressed={method === value}
              onClick={() => setMethod(value)}
              className={segmentClass(method === value, 'inline-flex items-center justify-center gap-1.5')}
            >
              <Icon className="size-4" aria-hidden="true" />
              {value}
            </button>
          ))}
        </div>
      </div>

      <FormField id={id('tip')} label="Tip" aside="Optional" error={show(tipError)}>
        <div className="flex flex-wrap gap-1.5">
          {TIP_OPTIONS.map((option) => {
            const value = option.tip(amount ?? 0)
            const active = tipChoice.from === 'preset' && tipChoice.label === option.label
            return (
              <Button
                key={option.label}
                type="button"
                size="sm"
                variant={active ? 'default' : 'outline'}
                aria-pressed={active}
                disabled={!amount || amount <= 0}
                onClick={() => setTipChoice({ from: 'preset', label: option.label })}
              >
                {option.label}
                <span className="tabular-nums opacity-70">{formatPrice(value)}</span>
              </Button>
            )
          })}
          <Input
            id={id('tip')}
            inputMode="decimal"
            autoComplete="off"
            value={tipValue}
            placeholder="0.00"
            onChange={(e) => setTipChoice({ from: 'tip', text: e.target.value })}
            className="h-8 w-24 tabular-nums"
            aria-invalid={!!show(tipError)}
            aria-describedby={fieldDescribedBy(id('tip'), { error: show(tipError) })}
          />
        </div>
      </FormField>

      <FormField id={id('total')} label="Total incl. tip" aside="Optional" error={show(totalError)}>
        <Input
          id={id('total')}
          inputMode="decimal"
          autoComplete="off"
          value={totalValue}
          placeholder={priceInputValue(amount ?? 0)}
          onChange={(e) => setTipChoice({ from: 'total', text: e.target.value })}
          className="h-8 w-28 tabular-nums"
          aria-invalid={!!show(totalError)}
          aria-describedby={fieldDescribedBy(id('total'), { error: show(totalError) })}
        />
      </FormField>

      {method === 'Cash' && (
        <div className="grid gap-3 rounded-md border border-border p-3">
          <FormField id={id('given')} label="Given" aside="Optional" error={show(givenError)}>
            <div className="flex flex-wrap gap-1.5">
              {cashSuggestions(due).map((value) => (
                <Button key={value} type="button" size="sm" variant="outline" onClick={() => setGivenText(priceInputValue(value))}>
                  {formatPrice(value)}
                </Button>
              ))}
              <Input
                id={id('given')}
                inputMode="decimal"
                autoComplete="off"
                value={givenText}
                placeholder={priceInputValue(due)}
                onChange={(e) => setGivenText(e.target.value)}
                className="h-8 w-24 tabular-nums"
                aria-invalid={!!show(givenError)}
                aria-describedby={fieldDescribedBy(id('given'), { error: show(givenError) })}
              />
            </div>
          </FormField>
          <div className="flex min-h-8 items-center justify-between gap-3">
            <span className="text-sm text-muted-foreground">Change</span>
            <div className="flex items-center gap-3">
              {given !== null && change !== null && change > 0 && (
                <Button type="button" size="sm" variant="outline" onClick={() => setTipChoice({ from: 'total', text: priceInputValue(given) })}>
                  Keep the change
                </Button>
              )}
              <span aria-live="polite" className={cn('text-lg font-semibold tabular-nums', change === null && 'text-muted-foreground')}>
                {formatPrice(change ?? 0)}
              </span>
            </div>
          </div>
        </div>
      )}

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={pay.isPending}>
          Cancel
        </Button>
        <Button type="submit" disabled={pay.isPending} aria-busy={pay.isPending}>
          {pay.isPending && <LoaderCircle className="animate-spin" aria-hidden="true" />}
          Pay {formatPrice(due)}
        </Button>
      </DialogFooter>
    </form>
  )
}
