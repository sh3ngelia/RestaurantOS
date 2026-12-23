import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { motion } from 'motion/react'
import { ChevronRight } from 'lucide-react'

import { StatusChip } from '@/components/StatusChip'
import { Skeleton } from '@/components/ui/skeleton'
import type { Role } from '@/config/roles'
import { OccupancyBar } from '@/features/tables/components/OccupancyBar'
import { countFloor } from '@/features/tables/floor'
import { useTables } from '@/features/tables/hooks'
import { getTablePermissions } from '@/features/tables/permissions'
import { useDayReservations } from '@/features/reservations/hooks'
import { canUseReservations } from '@/features/reservations/permissions'
import { summarizeDay } from '@/features/reservations/summary'
import { todayKey } from '@/lib/dates'
import { FAST } from '@/lib/motion'
import { cn } from '@/lib/utils'
import { useHubGroup } from '@/realtime/useRealtime'
import { useActiveStations, useKitchenStats, useKitchenTickets } from '@/features/kitchen/hooks'
import { isFinished, isHeldOnly } from '@/features/kitchen/rules'
import { choiceLabel, choiceToView, modeForRole, readChoice, resolveChoice } from '@/features/kitchen/station-choice'
import { useMenuItems } from '@/features/menu/hooks'
import { getMenuPermissions } from '@/features/menu/permissions'
import { useOpenOrders } from '@/features/orders/hooks'
import { useDaySummary } from '@/features/reports/hooks'
import { formatPrice } from '@/lib/format'
import { getOrderPermissions } from '@/features/orders/permissions'
import { summarizeOrder } from '@/features/orders/rules'

type LiveSource = 'tablesSeated' | 'coversTonight' | 'openTickets' | 'itemsOut' | 'avgTicketTime' | 'checksSettled' | 'netSales' | 'avgCheck'

interface StatDefinition {
  label: string
  source: string
  roles: readonly Role[]
  /** Shown with real data when the viewer can reach the backing module; a placeholder otherwise. */
  live?: LiveSource
}

/** KPIs per role. Placeholders are wired to their module's endpoint as each module ships. */
const STATS: readonly StatDefinition[] = [
  { label: 'Covers tonight', source: 'Reservations', roles: ['Host', 'Waiter', 'Manager'], live: 'coversTonight' },
  { label: 'Tables seated', source: 'Tables', roles: ['Host', 'Waiter', 'Manager'], live: 'tablesSeated' },
  { label: 'Open tickets', source: 'Orders', roles: ['Waiter', 'Kitchen', 'Bar', 'Manager'], live: 'openTickets' },
  { label: "Items 86'd", source: 'Menu', roles: ['Kitchen', 'Bar', 'Manager'], live: 'itemsOut' },
  { label: 'Avg. ticket time', source: 'Kitchen Display', roles: ['Kitchen', 'Bar', 'Manager'], live: 'avgTicketTime' },
  { label: 'Checks settled', source: 'Payments', roles: ['Waiter', 'Accountant'], live: 'checksSettled' },
  { label: 'Net sales', source: 'Payments', roles: ['Manager', 'Accountant'], live: 'netSales' },
  { label: 'Avg. check', source: 'Reports', roles: ['Accountant'], live: 'avgCheck' },
]

const LIVE_ACCESS: Record<LiveSource, (role: Role) => boolean> = {
  tablesSeated: (role) => getTablePermissions(role).canUseFloor,
  coversTonight: canUseReservations,
  openTickets: (role) => getOrderPermissions(role).canTakeOrders,
  itemsOut: (role) => getMenuPermissions(role).canToggleAvailability,
  avgTicketTime: (role) => role === 'Kitchen' || role === 'Bar' || role === 'Manager',
  checksSettled: (role) => role === 'Waiter' || role === 'Accountant' || role === 'Manager',
  netSales: (role) => role === 'Accountant' || role === 'Manager',
  avgCheck: (role) => role === 'Accountant' || role === 'Manager',
}

const MAX_STATS = 4

export function StatsRow({ role }: { role: Role }) {
  const stats = STATS.filter((s) => s.roles.includes(role)).slice(0, MAX_STATS)

  return (
    <section aria-labelledby="stats-heading">
      <h2 id="stats-heading" className="sr-only">
        Today
      </h2>
      <div className="grid grid-cols-2 gap-2 xl:grid-cols-4">
        {stats.map((stat) =>
          stat.live === 'tablesSeated' && LIVE_ACCESS.tablesSeated(role) ? (
            <TablesSeatedStat key={stat.label} label={stat.label} />
          ) : stat.live === 'coversTonight' && LIVE_ACCESS.coversTonight(role) ? (
            <CoversTonightStat key={stat.label} label={stat.label} />
          ) : stat.live === 'openTickets' && (role === 'Kitchen' || role === 'Bar') ? (
            <StationTicketsStat key={stat.label} label={stat.label} role={role} />
          ) : stat.live === 'itemsOut' && LIVE_ACCESS.itemsOut(role) ? (
            <ItemsOutStat key={stat.label} label={stat.label} role={role} />
          ) : stat.live === 'openTickets' && LIVE_ACCESS.openTickets(role) ? (
            <OpenTicketsStat key={stat.label} label={stat.label} />
          ) : stat.live === 'avgTicketTime' && LIVE_ACCESS.avgTicketTime(role) ? (
            <AvgTicketTimeStat key={stat.label} label={stat.label} role={role} />
          ) : (stat.live === 'checksSettled' || stat.live === 'netSales' || stat.live === 'avgCheck') && LIVE_ACCESS[stat.live](role) ? (
            <DaySummaryStat key={stat.label} label={stat.label} kind={stat.live} role={role} />
          ) : (
            <PlaceholderStat key={stat.label} stat={stat} />
          ),
        )}
      </div>
    </section>
  )
}

const statFrame = 'flex h-full min-h-24 flex-col rounded-md border bg-card p-3'
const statValue = 'mt-1 text-2xl leading-none font-semibold tabular-nums'
const statCaption = 'mt-auto truncate pt-2 text-xs text-muted-foreground'

/** A stat whose module hasn't shipped: a dash, not a fake chart. */
function PlaceholderStat({ stat }: { stat: StatDefinition }) {
  return (
    <div className={cn(statFrame, 'border-border')}>
      <p className="text-[13px] text-muted-foreground">{stat.label}</p>
      <p className={cn(statValue, 'text-muted-foreground')}>
        <span aria-hidden="true">—</span>
        <span className="sr-only">No data yet</span>
      </p>
    </div>
  )
}

/** A live stat that links to its module. */
function StatLink({
  to,
  label,
  ariaLabel,
  busy,
  highlight = false,
  children,
}: {
  to: string
  label: string
  ariaLabel: string
  busy: boolean
  highlight?: boolean
  children: ReactNode
}) {
  return (
    <Link
      to={to}
      aria-busy={busy}
      aria-label={ariaLabel}
      className={cn(
        statFrame,
        'group outline-none transition-colors duration-150 hover:border-border-strong focus-visible:ring-2 focus-visible:ring-ring',
        highlight ? 'border-status-attention' : 'border-border',
      )}
    >
      <span className="flex items-center justify-between gap-2">
        <span className="text-[13px] text-muted-foreground">{label}</span>
        <ChevronRight className="size-3.5 text-muted-foreground group-hover:text-foreground" aria-hidden="true" />
      </span>
      {children}
    </Link>
  )
}

function StatLoading() {
  return (
    <>
      <Skeleton className="mt-1 h-6 w-14" />
      <Skeleton className="mt-auto h-3 w-24" />
    </>
  )
}

function TablesSeatedStat({ label }: { label: string }) {
  const tables = useTables()
  const counts = countFloor(tables.data ?? [])

  let body: ReactNode
  if (tables.isPending) {
    body = <StatLoading />
  } else if (tables.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load tables.</p>
  } else {
    body = (
      <>
        <p className={statValue}>
          {counts.byStatus.Occupied}
          <span className="text-sm font-normal text-muted-foreground"> / {counts.total}</span>
        </p>
        <OccupancyBar counts={counts} className="mt-2" />
        <p className={statCaption}>{counts.coversSeated} covers seated</p>
      </>
    )
  }

  return (
    <StatLink
      to="/m/tables"
      label={label}
      busy={tables.isPending}
      ariaLabel={
        tables.isSuccess ? `${label}: ${counts.byStatus.Occupied} of ${counts.total}. Open tables.` : `${label}. Open tables.`
      }
    >
      {body}
    </StatLink>
  )
}

function CoversTonightStat({ label }: { label: string }) {
  const reservations = useDayReservations(todayKey())
  const summary = summarizeDay(reservations.data ?? [])
  const arrivedShare = summary.coversExpected > 0 ? (summary.coversArrived / summary.coversExpected) * 100 : 0

  let body: ReactNode
  if (reservations.isPending) {
    body = <StatLoading />
  } else if (reservations.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load reservations.</p>
  } else {
    body = (
      <>
        <p className={statValue}>{summary.coversExpected}</p>
        <div className="mt-2 h-1 w-full overflow-hidden rounded-sm bg-border-strong" aria-hidden="true">
          <motion.div
            className="h-full bg-status-active"
            initial={false}
            animate={{ width: `${arrivedShare}%` }}
            transition={FAST}
          />
        </div>
        <p className={statCaption}>
          {summary.active} {summary.active === 1 ? 'booking' : 'bookings'} · {summary.coversArrived} arrived
        </p>
      </>
    )
  }

  return (
    <StatLink
      to="/m/reservations"
      label={label}
      busy={reservations.isPending}
      ariaLabel={
        reservations.isSuccess
          ? `${label}: ${summary.coversExpected} covers expected, ${summary.coversArrived} guests arrived. Open reservations.`
          : `${label}. Open reservations.`
      }
    >
      {body}
    </StatLink>
  )
}

/**
 * Kitchen and Bar: tickets waiting on this device's Kitchen Display station (the one it
 * remembers, else the role's default). Joins that station's hub group so the count stays live.
 */
function StationTicketsStat({ label, role }: { label: string; role: Role }) {
  const mode = modeForRole(role)
  const stations = useActiveStations()
  const choice = stations.isSuccess ? resolveChoice(readChoice(mode), mode, role, stations.active) : null
  const view = choice ? choiceToView(choice) : null
  useHubGroup(view)
  const tickets = useKitchenTickets(view)
  const where = choice ? choiceLabel(choice, role, stations.active) : ''
  // Tickets with something to cook; ones only waiting for their course are counted apart.
  const screen = view?.kind ?? 'station'
  const count = tickets.data?.filter((t) => !isHeldOnly(t, screen) && !isFinished(t, screen)).length ?? 0
  const onHold = tickets.data?.filter((t) => isHeldOnly(t, screen)).length ?? 0

  let body: ReactNode
  if (stations.isPending || tickets.isPending) {
    body = <StatLoading />
  } else if (stations.isError || tickets.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load tickets.</p>
  } else {
    body = (
      <>
        <p className={statValue}>{count}</p>
        <p className={statCaption}>
          {where}
          {onHold > 0 && ` · ${onHold} on hold`}
        </p>
      </>
    )
  }

  return (
    <StatLink
      to={`/m/${mode}`}
      label={label}
      busy={tickets.isPending}
      ariaLabel={tickets.isSuccess ? `${label}: ${count} at ${where}. Open the Kitchen Display.` : `${label}. Open the Kitchen Display.`}
    >
      {body}
    </StatLink>
  )
}

/**
 * Unavailable items on the viewer's side of the menu: Kitchen-type for Kitchen, Bar-type for
 * Bar, every item for a Manager (the same split as who may 86 them). Zero is a real answer.
 */
function ItemsOutStat({ label, role }: { label: string; role: Role }) {
  const items = useMenuItems()
  const scope = getMenuPermissions(role).availabilityScope
  const count = (items.data ?? []).filter((i) => !i.isAvailable && (scope === 'all' || i.stationType === scope)).length
  const side = scope === 'Bar' ? 'drinks' : scope === 'Kitchen' ? 'kitchen dishes' : 'across the menu'

  let body: ReactNode
  if (items.isPending) {
    body = <StatLoading />
  } else if (items.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load the menu.</p>
  } else {
    body = (
      <>
        <p className={statValue}>{count}</p>
        <p className={statCaption}>{side}</p>
      </>
    )
  }

  return (
    <StatLink
      to="/m/menu"
      label={label}
      busy={items.isPending}
      ariaLabel={items.isSuccess ? `${label}: ${count} ${side}. Open the menu.` : `${label}. Open the menu.`}
    >
      {body}
    </StatLink>
  )
}

/** 754 seconds -> "12:34". */
function formatDuration(totalSeconds: number) {
  const minutes = Math.floor(totalSeconds / 60)
  const seconds = Math.round(totalSeconds % 60)
  return `${minutes}:${String(seconds).padStart(2, '0')}`
}

/**
 * Today's average time from fired to ready: the kitchen's own items for Kitchen, drinks for Bar,
 * every station for a Manager. Refreshed with the tickets by the hub's OrderChanged event.
 */
function AvgTicketTimeStat({ label, role }: { label: string; role: Role }) {
  const type = role === 'Kitchen' ? 'Kitchen' : role === 'Bar' ? 'Bar' : null
  const stats = useKitchenStats(type)
  const seconds = stats.data?.averageTicketSeconds ?? null
  const completed = stats.data?.completedItems ?? 0
  const scope = type === 'Bar' ? 'drinks' : type === 'Kitchen' ? 'kitchen items' : 'items'

  let body: ReactNode
  if (stats.isPending) {
    body = <StatLoading />
  } else if (stats.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load ticket times.</p>
  } else {
    body = (
      <>
        <p className={cn(statValue, seconds === null && 'text-muted-foreground')}>
          {seconds === null ? '—' : formatDuration(seconds)}
          {seconds !== null && <span className="text-sm font-normal text-muted-foreground"> min</span>}
        </p>
        <p className={statCaption}>
          {completed} {scope} ready today
        </p>
      </>
    )
  }

  return (
    <StatLink
      to={`/m/${modeForRole(role)}`}
      label={label}
      busy={stats.isPending}
      ariaLabel={
        stats.isSuccess && seconds !== null
          ? `${label}: ${formatDuration(seconds)} minutes over ${completed} ${scope} today. Open the Kitchen Display.`
          : `${label}: nothing ready yet today. Open the Kitchen Display.`
      }
    >
      {body}
    </StatLink>
  )
}

/**
 * Today's settled checks, net sales or average check from the daily report. A waiter sees only
 * their own checks and no sales figures; the server enforces that too.
 */
function DaySummaryStat({ label, kind, role }: { label: string; kind: 'checksSettled' | 'netSales' | 'avgCheck'; role: Role }) {
  const summary = useDaySummary()
  const data = summary.data
  const to = role === 'Waiter' ? '/m/orders' : '/m/reports'
  const target = role === 'Waiter' ? 'Open orders.' : 'Open the daily report.'

  let value = ''
  let caption = ''
  if (data) {
    const checks = `${data.checksSettled} ${data.checksSettled === 1 ? 'check' : 'checks'}`
    if (kind === 'checksSettled') {
      value = String(data.checksSettled)
      caption = role === 'Waiter' ? 'Paid and closed by you' : 'Paid and closed today'
    } else if (kind === 'netSales') {
      value = formatPrice(data.netSales ?? 0)
      caption = `${checks} · before VAT`
    } else {
      value = formatPrice(data.averageCheck ?? 0)
      caption = `Gross over ${checks}`
    }
  }

  let body: ReactNode
  if (summary.isPending) {
    body = <StatLoading />
  } else if (summary.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load today’s figures.</p>
  } else {
    body = (
      <>
        <p className={statValue}>{value}</p>
        <p className={statCaption}>{caption}</p>
      </>
    )
  }

  return (
    <StatLink to={to} label={label} busy={summary.isPending} ariaLabel={data ? `${label}: ${value}, ${caption}. ${target}` : `${label}. ${target}`}>
      {body}
    </StatLink>
  )
}

function OpenTicketsStat({ label }: { label: string }) {
  const orders = useOpenOrders()
  const list = orders.data ?? []
  const readyTables = list.filter((o) => summarizeOrder(o).ready > 0).length
  const inKitchen = list.reduce((sum, o) => {
    const s = summarizeOrder(o)
    return sum + s.sent + s.preparing
  }, 0)

  let body: ReactNode
  if (orders.isPending) {
    body = <StatLoading />
  } else if (orders.isError) {
    body = <p className="mt-1 text-sm text-muted-foreground">Couldn’t load orders.</p>
  } else {
    body = (
      <>
        <p className={statValue}>{list.length}</p>
        <p className="mt-auto pt-2">
          {readyTables > 0 ? (
            <StatusChip tone="attention">
              {readyTables} {readyTables === 1 ? 'table' : 'tables'} ready
            </StatusChip>
          ) : (
            <span className="text-xs text-muted-foreground">
              {inKitchen} {inKitchen === 1 ? 'item' : 'items'} in progress
            </span>
          )}
        </p>
      </>
    )
  }

  return (
    <StatLink
      to="/m/orders"
      label={label}
      busy={orders.isPending}
      highlight={readyTables > 0}
      ariaLabel={
        orders.isSuccess ? `${label}: ${list.length} open, ${readyTables} with food ready. Open orders.` : `${label}. Open orders.`
      }
    >
      {body}
    </StatLink>
  )
}
