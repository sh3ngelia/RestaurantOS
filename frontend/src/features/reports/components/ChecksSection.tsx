import { useId, useState } from 'react'
import { Search } from 'lucide-react'

import type { CheckStatus, ReportCheck } from '@/api/reports'
import { StatusChip } from '@/components/StatusChip'
import { Input } from '@/components/ui/input'
import { formatPrice } from '@/lib/format'
import type { StatusTone } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import { td, tdNumber, th, thNumber } from '../table'
import { Section } from './Section'

const STATUS_TONES: Record<CheckStatus, StatusTone> = { Closed: 'neutral', Cancelled: 'muted', Voided: 'warning' }

/** "2026-12-20T19:42:31" (restaurant time from the API) -> "19:42". */
const timeOf = (closedAt: string) => closedAt.slice(11, 16)

// Every check of a day starts with the same date, so "01" should find check 001, not every check on the 1st.
function matches(orderNumber: string, term: string) {
  if (term.includes('-') || orderNumber.startsWith(term)) return orderNumber.includes(term)
  return orderNumber.slice(orderNumber.indexOf('-') + 1).includes(term)
}

export function ChecksSection({ checks }: { checks: ReportCheck[] }) {
  const searchId = useId()
  const [search, setSearch] = useState('')
  const term = search.trim().replace(/^#/, '')
  const shown = term ? checks.filter((check) => matches(check.orderNumber, term)) : checks

  return (
    <Section
      title="Checks"
      description={`${checks.length} ${checks.length === 1 ? 'check' : 'checks'} on this day, newest first.`}
      actions={
        <div className="relative w-48 shrink-0">
          <Search className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <label htmlFor={searchId} className="sr-only">
            Search by order number
          </label>
          <Input
            id={searchId}
            type="search"
            autoComplete="off"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Order number"
            className="h-8 pl-8"
          />
        </div>
      }
    >
      {shown.length === 0 ? (
        <p className="text-sm text-muted-foreground" role="status">
          No order number contains “{term}”.
        </p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[40rem] text-sm">
            <thead>
              <tr>
                <th className={th}>Closed</th>
                <th className={th}>Order</th>
                <th className={th}>Table</th>
                <th className={th}>Waiter</th>
                <th className={th}>Paid by</th>
                <th className={thNumber}>Tip</th>
                <th className={thNumber}>Total</th>
                <th className={cn(th, 'pl-4')}>Status</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {shown.map((check) => {
                const settled = check.status === 'Closed'
                return (
                  <tr key={check.orderId}>
                    <td className={cn(td, 'tabular-nums')}>{timeOf(check.closedAt)}</td>
                    <td className={cn(td, 'font-medium tabular-nums')}>#{check.orderNumber}</td>
                    <td className={cn(td, check.tableNumber === null && 'text-muted-foreground')}>{check.tableNumber ?? 'No table'}</td>
                    <td className={cn(td, check.waiterName === null && 'text-muted-foreground')}>{check.waiterName ?? 'Nobody'}</td>
                    <td className={cn(td, check.paidBy === null && 'text-muted-foreground')}>{check.paidBy ?? 'Not paid'}</td>
                    <td className={cn(tdNumber, check.tip === 0 && 'text-muted-foreground')}>{formatPrice(check.tip)}</td>
                    <td className={cn(tdNumber, !settled && 'text-muted-foreground line-through')}>{formatPrice(check.total)}</td>
                    <td className={cn(td, 'pl-4')}>
                      <StatusChip tone={STATUS_TONES[check.status]}>{check.status}</StatusChip>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      )}
    </Section>
  )
}
