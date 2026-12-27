import { Fragment, type ReactNode } from 'react'

import type { Receipt } from '@/api/orders'
import { formatPrice } from '@/lib/format'
import { cn } from '@/lib/utils'
import { sumAmounts } from '../payment'

/** "2026-12-20T19:42:31" (Berlin wall-clock time from the API) -> "20.12.2026 19:42". */
function formatIssuedAt(value: string) {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})/.exec(value)
  return match ? `${match[3]}.${match[2]}.${match[1]} ${match[4]}:${match[5]}` : value
}

const rule = 'border-t border-dashed border-border-strong'

export function ReceiptView({ receipt, className }: { receipt: Receipt; className?: string }) {
  return (
    <article
      aria-label={`Receipt for order ${receipt.orderNumber}`}
      className={cn('mx-auto w-full max-w-sm rounded-md border border-border bg-card p-5 text-[13px]', className)}
    >
      <header className="text-center">
        <h2 className="text-base font-semibold">{receipt.restaurantName}</h2>
        {receipt.restaurantAddress.map((line) => (
          <p key={line} className="text-muted-foreground">
            {line}
          </p>
        ))}
      </header>

      <dl className="mt-4 grid grid-cols-[auto_1fr] gap-x-3 gap-y-0.5">
        <Detail label="Order">#{receipt.orderNumber}</Detail>
        {receipt.tableNumber !== null && <Detail label="Table">{receipt.tableNumber}</Detail>}
        {receipt.waiterName && <Detail label="Waiter">{receipt.waiterName}</Detail>}
        <Detail label="Date">{formatIssuedAt(receipt.issuedAt)}</Detail>
      </dl>

      <table className={cn('mt-3 w-full', rule)}>
        <thead className="sr-only">
          <tr>
            <th>Quantity</th>
            <th>Item</th>
            <th>Total</th>
            <th>VAT</th>
          </tr>
        </thead>
        <tbody>
          {receipt.lines.map((line, index) => (
            <Fragment key={index}>
              <tr className="align-top">
                <td className="w-8 pt-1.5 tabular-nums">{line.quantity}×</td>
                <td className="pt-1.5 pr-2">
                  {line.name}
                  {line.quantity > 1 && <span className="block text-xs text-muted-foreground">{formatPrice(line.unitPrice)} each</span>}
                </td>
                <td className="pt-1.5 text-right tabular-nums">{formatPrice(line.total)}</td>
                <td className="w-5 pt-1.5 pl-1.5 text-right">{line.vatLetter}</td>
              </tr>
              {line.options.map((option, optionIndex) => (
                <tr key={optionIndex} className="align-top">
                  <td />
                  <td className="pr-2 pl-2">+ {option.name}</td>
                  <td className="text-right tabular-nums">{option.total > 0 && formatPrice(option.total)}</td>
                  <td className="pl-1.5 text-right">{option.total > 0 && option.vatLetter}</td>
                </tr>
              ))}
            </Fragment>
          ))}
        </tbody>
      </table>

      <p className={cn('mt-2 flex items-baseline justify-between pt-2 text-base font-semibold', rule)}>
        <span>Total</span>
        <span className="tabular-nums">{formatPrice(receipt.total)}</span>
      </p>

      <table className="mt-3 w-full">
        <caption className="sr-only">VAT included</caption>
        <thead>
          <tr className="text-muted-foreground">
            <th className="text-left font-normal">VAT</th>
            <th className="text-right font-normal">Net</th>
            <th className="text-right font-normal">VAT</th>
            <th className="text-right font-normal">Gross</th>
          </tr>
        </thead>
        <tbody>
          {receipt.vat.map((line) => (
            <tr key={line.letter}>
              <td>
                {line.letter} {line.percent}%
              </td>
              <td className="text-right tabular-nums">{formatPrice(line.net)}</td>
              <td className="text-right tabular-nums">{formatPrice(line.vat)}</td>
              <td className="text-right tabular-nums">{formatPrice(line.gross)}</td>
            </tr>
          ))}
        </tbody>
      </table>

      {receipt.payments.length > 0 && (
        <ul className={cn('mt-3 space-y-1.5 pt-2', rule)}>
          {receipt.payments.map((payment, index) => (
            <li key={index}>
              <Row label={payment.method}>{formatPrice(payment.amount)}</Row>
              {payment.tip > 0 && (
                <>
                  <Row label="Tip" muted>{formatPrice(payment.tip)}</Row>
                  <Row label="Total incl. tip" muted>{formatPrice(sumAmounts([payment.amount, payment.tip]))}</Row>
                </>
              )}
              {payment.amountTendered !== null && <Row label="Given" muted>{formatPrice(payment.amountTendered)}</Row>}
              {payment.change !== null && <Row label="Change" muted>{formatPrice(payment.change)}</Row>}
            </li>
          ))}
        </ul>
      )}
      {receipt.balance > 0 && (
        <p className="mt-2 flex items-baseline justify-between font-semibold">
          <span>Still open</span>
          <span className="tabular-nums">{formatPrice(receipt.balance)}</span>
        </p>
      )}

      <p className={cn('mt-4 pt-3 text-center text-xs text-muted-foreground', rule)}>{receipt.notice}</p>
    </article>
  )
}

function Detail({ label, children }: { label: string; children: ReactNode }) {
  return (
    <>
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="text-right">{children}</dd>
    </>
  )
}

function Row({ label, muted = false, children }: { label: string; muted?: boolean; children: ReactNode }) {
  return (
    <p className={cn('flex items-baseline justify-between', muted && 'text-muted-foreground')}>
      <span>{label}</span>
      <span className="tabular-nums">{children}</span>
    </p>
  )
}
