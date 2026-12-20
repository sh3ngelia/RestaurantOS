import { useId, useState, type ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { CircleAlert, ReceiptText, RefreshCw, Settings2 } from 'lucide-react'

import { getErrorMessage } from '@/api/errors'
import type { DailyReport, TipDistribution } from '@/api/reports'
import { EmptyState } from '@/components/EmptyState'
import { PageHeader } from '@/components/PageHeader'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { useSession } from '@/features/auth/useAuth'
import { DayNav } from '@/features/reservations/components/DayNav'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { formatDay, isDayKey, todayKey } from '@/lib/dates'
import { formatPrice } from '@/lib/format'
import { STATUS_TONE_CLASSES } from '@/lib/status-tones'
import { cn } from '@/lib/utils'
import { useDailyReport } from './hooks'
import { TIP_GROUP_LABELS, membersByGroup, withNobodyTicked } from './tips'

const th = 'pb-1.5 text-left text-xs font-normal text-muted-foreground'
const thNumber = cn(th, 'text-right')
const td = 'py-1.5'
const tdNumber = 'py-1.5 text-right tabular-nums'

/** The accountant's day: sales, VAT, payments, tips and how the tips are shared. */
export function ReportsPage() {
  useDocumentTitle('Daily report')
  const session = useSession()
  const [searchParams, setSearchParams] = useSearchParams()
  const requested = searchParams.get('date')
  const dayKey = isDayKey(requested) ? requested : todayKey()
  // Ticks belong to one day; another day starts from the server's defaults again.
  const [ticks, setTicks] = useState<{ day: string; worked: string[] | null }>({ day: dayKey, worked: null })
  const worked = ticks.day === dayKey ? ticks.worked : null
  const nobodyTicked = worked !== null && worked.length === 0

  const query = useDailyReport(dayKey, nobodyTicked ? null : worked)
  const report = query.data

  function changeDay(next: string) {
    setSearchParams(next === todayKey() ? {} : { date: next }, { replace: true, preventScrollReset: true })
  }

  let body: ReactNode
  if (query.isPending) {
    body = (
      <div className="space-y-4" role="status" aria-label="Loading the report">
        <div className="grid grid-cols-2 gap-2 md:grid-cols-3 xl:grid-cols-5">
          {Array.from({ length: 5 }, (_, i) => (
            <Skeleton key={i} className="h-20 rounded-md" />
          ))}
        </div>
        <Skeleton className="h-64 rounded-md" />
      </div>
    )
  } else if (query.isError || !report) {
    body = (
      <EmptyState
        icon={CircleAlert}
        title="Couldn’t load the report"
        description={getErrorMessage(query.error)}
        action={
          <Button variant="outline" onClick={() => void query.refetch()}>
            <RefreshCw aria-hidden="true" />
            Try again
          </Button>
        }
      />
    )
  } else if (report.closedOrders === 0 && report.cancelled.count === 0 && report.voided.count === 0) {
    body = (
      <EmptyState
        icon={ReceiptText}
        title="Nothing settled on this day"
        description="Checks appear here once they are paid and closed."
      />
    )
  } else {
    body = (
      <ReportBody
        report={report}
        distribution={nobodyTicked ? withNobodyTicked(report.tipDistribution) : report.tipDistribution}
        worked={worked}
        refreshing={query.isPlaceholderData}
        onWorkedChange={(next) => setTicks({ day: dayKey, worked: next })}
      />
    )
  }

  return (
    <div className="space-y-5">
      <PageHeader
        title="Daily report"
        description={formatDay(dayKey)}
        actions={
          <>
            <DayNav dayKey={dayKey} onChange={changeDay} />
            {session.role === 'Manager' && (
              <Button asChild variant="outline">
                <Link to="/m/reports/tip-shares">
                  <Settings2 aria-hidden="true" />
                  Tip shares
                </Link>
              </Button>
            )}
          </>
        }
      />
      {body}
    </div>
  )
}

interface ReportBodyProps {
  report: DailyReport
  distribution: TipDistribution
  /** Null while the server's default ticks apply. */
  worked: string[] | null
  refreshing: boolean
  onWorkedChange: (worked: string[] | null) => void
}

function ReportBody({ report, distribution, worked, refreshing, onWorkedChange }: ReportBodyProps) {
  const ticked = new Set(worked ?? distribution.staff.filter((s) => s.worked).map((s) => s.userId))
  const vatTotal = report.vat.reduce((sum, line) => sum + line.vat, 0)

  function toggle(userId: string) {
    const next = new Set(ticked)
    if (next.has(userId)) next.delete(userId)
    else next.add(userId)
    onWorkedChange([...next])
  }

  return (
    <div className="space-y-4">
      <section aria-label="Totals" className="grid grid-cols-2 gap-2 md:grid-cols-3 xl:grid-cols-5">
        <Figure label="Closed checks" value={report.closedOrders} />
        <Figure label="Gross sales" value={formatPrice(report.grossSales)} caption="VAT included" />
        <Figure label="Net sales" value={formatPrice(report.netSales)} caption="Before VAT" />
        <Figure label="Average check" value={formatPrice(report.averageCheck)} caption="Gross per check" />
        <Figure label="Tips" value={formatPrice(report.tipTotal)} caption="Not part of sales" />
      </section>

      <div className="grid gap-4 lg:grid-cols-2">
        <Section title="VAT">
          <table className="w-full text-sm">
            <thead>
              <tr>
                <th className={th}>Rate</th>
                <th className={thNumber}>Net</th>
                <th className={thNumber}>VAT</th>
                <th className={thNumber}>Gross</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {report.vat.map((line) => (
                <tr key={line.rate}>
                  <td className={td}>
                    {line.letter} · {line.percent}%
                  </td>
                  <td className={tdNumber}>{formatPrice(line.net)}</td>
                  <td className={tdNumber}>{formatPrice(line.vat)}</td>
                  <td className={tdNumber}>{formatPrice(line.gross)}</td>
                </tr>
              ))}
            </tbody>
            <tfoot className="border-t border-border-strong font-medium">
              <tr>
                <td className={td}>Total</td>
                <td className={tdNumber}>{formatPrice(report.netSales)}</td>
                <td className={tdNumber}>{formatPrice(vatTotal)}</td>
                <td className={tdNumber}>{formatPrice(report.grossSales)}</td>
              </tr>
            </tfoot>
          </table>
        </Section>

        <Section title="Payments by method">
          {report.paymentsByMethod.length === 0 ? (
            <p className="text-sm text-muted-foreground">No payments.</p>
          ) : (
            <table className="w-full text-sm">
              <thead>
                <tr>
                  <th className={th}>Method</th>
                  <th className={thNumber}>Payments</th>
                  <th className={thNumber}>Amount</th>
                  <th className={thNumber}>Tips</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {report.paymentsByMethod.map((line) => (
                  <tr key={line.method}>
                    <td className={td}>{line.method}</td>
                    <td className={tdNumber}>{line.count}</td>
                    <td className={tdNumber}>{formatPrice(line.amount)}</td>
                    <td className={tdNumber}>{formatPrice(line.tips)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <dl className="mt-4 grid grid-cols-[1fr_auto_auto] gap-x-4 gap-y-1 border-t border-border pt-3 text-sm">
            <Loss label="Cancelled orders" count={report.cancelled.count} value={report.cancelled.value} />
            <Loss label="Voided orders" count={report.voided.count} value={report.voided.value} />
          </dl>
        </Section>
      </div>

      <Section title="Takings by staff" description="Cash includes cash tips, so it matches what each person hands over.">
        {report.takingsByStaff.length === 0 ? (
          <p className="text-sm text-muted-foreground">Nobody took a payment.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[32rem] text-sm">
              <thead>
                <tr>
                  <th className={th}>Name</th>
                  <th className={thNumber}>Payments</th>
                  <th className={thNumber}>Cash</th>
                  <th className={thNumber}>Card</th>
                  <th className={thNumber}>Tips received</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {report.takingsByStaff.map((line) => (
                  <tr key={line.userId}>
                    <td className={td}>
                      {line.fullName} <span className="text-xs text-muted-foreground">{line.role}</span>
                    </td>
                    <td className={tdNumber}>{line.payments}</td>
                    <td className={tdNumber}>{formatPrice(line.cash)}</td>
                    <td className={tdNumber}>{formatPrice(line.card)}</td>
                    <td className={tdNumber}>{formatPrice(line.tips)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Section>

      <Section
        title="Tip distribution"
        description="Tick who worked. The tips are split by group share, then equally inside each group."
        actions={
          worked !== null && (
            <Button variant="ghost" size="sm" onClick={() => onWorkedChange(null)}>
              Tick who took payments
            </Button>
          )
        }
      >
        <div aria-busy={refreshing} className={cn('space-y-4 transition-opacity duration-150', refreshing && 'opacity-60')}>
          <ul className="grid gap-2 sm:grid-cols-3">
            {distribution.groups.map((group) => (
              <li key={group.group} className="rounded-md border border-border p-3">
                <p className="text-[13px] text-muted-foreground">
                  {TIP_GROUP_LABELS[group.group].title} · {group.sharePercent}%
                </p>
                <p className="mt-1 text-lg leading-none font-semibold tabular-nums">{formatPrice(group.amount)}</p>
              </li>
            ))}
          </ul>

          {distribution.undistributed > 0 && (
            <p className={cn('rounded-md border px-3 py-2 text-sm', STATUS_TONE_CLASSES.warning.surface)}>
              {formatPrice(distribution.undistributed)} is not shared out yet. Tick who worked.
            </p>
          )}

          <div className="grid gap-4 md:grid-cols-3">
            {membersByGroup(distribution.staff).map(({ group, members }) => (
              <fieldset key={group}>
                <legend className="mb-1 text-xs font-medium text-muted-foreground">{TIP_GROUP_LABELS[group].who}</legend>
                <ul className="divide-y divide-border">
                  {members.map((member) => (
                    <li key={member.userId}>
                      <label className="touch-target flex cursor-pointer items-center gap-3 py-2 text-sm">
                        <input
                          type="checkbox"
                          className="size-4 shrink-0 accent-foreground"
                          checked={ticked.has(member.userId)}
                          onChange={() => toggle(member.userId)}
                        />
                        <span className="min-w-0 flex-1 truncate">{member.fullName}</span>
                        <span className={cn('tabular-nums', member.amount === 0 && 'text-muted-foreground')}>
                          {formatPrice(member.amount)}
                        </span>
                      </label>
                    </li>
                  ))}
                </ul>
              </fieldset>
            ))}
          </div>
        </div>
      </Section>
    </div>
  )
}

function Figure({ label, value, caption }: { label: string; value: ReactNode; caption?: string }) {
  return (
    <div className="flex min-h-20 flex-col rounded-md border border-border bg-card p-3">
      <p className="text-[13px] text-muted-foreground">{label}</p>
      <p className="mt-1 text-2xl leading-none font-semibold tabular-nums">{value}</p>
      {caption && <p className="mt-auto pt-2 text-xs text-muted-foreground">{caption}</p>}
    </div>
  )
}

function Section({
  title,
  description,
  actions,
  children,
}: {
  title: string
  description?: string
  actions?: ReactNode
  children: ReactNode
}) {
  const headingId = useId()
  return (
    <section aria-labelledby={headingId} className="rounded-md border border-border bg-card">
      <div className="flex items-start justify-between gap-3 border-b border-border px-4 py-2.5">
        <div>
          <h2 id={headingId} className="text-sm font-semibold">
            {title}
          </h2>
          {description && <p className="mt-0.5 text-xs text-muted-foreground">{description}</p>}
        </div>
        {actions}
      </div>
      <div className="p-4">{children}</div>
    </section>
  )
}

function Loss({ label, count, value }: { label: string; count: number; value: number }) {
  return (
    <>
      <dt className="text-muted-foreground">{label}</dt>
      <dd className="text-right tabular-nums">{count}</dd>
      <dd className="text-right tabular-nums">{formatPrice(value)}</dd>
    </>
  )
}
