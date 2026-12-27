import { useEffect, useMemo, useState } from 'react'
import { CircleAlert, Maximize, Minimize, RefreshCw } from 'lucide-react'
import { toast } from 'sonner'

import { ApiError, getErrorMessage } from '@/api/errors'
import type { KitchenTicket } from '@/api/kitchen'
import { ConnectionStatus } from '@/components/ConnectionStatus'
import { EmptyState } from '@/components/EmptyState'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectSeparator, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { useSession } from '@/features/auth/useAuth'
import { notifyOrderError } from '@/features/orders/hooks'
import { STATION_ICONS } from '@/features/stations/icons'
import { useDocumentTitle } from '@/hooks/useDocumentTitle'
import { useMediaQuery } from '@/hooks/useMediaQuery'
import { useNow } from '@/hooks/useNow'
import { cn } from '@/lib/utils'
import { useHubGroup } from '@/realtime/useRealtime'
import { AllDayPanel } from './components/AllDayPanel'
import { DoneSection } from './components/DoneSection'
import { PassTicket } from './components/PassTicket'
import { StationTicket } from './components/StationTicket'
import { TICKET_COLUMNS, TicketColumns } from './components/TicketColumns'
import type { TicketMarks } from './components/TicketFrame'
import { useActiveStations, useAdvanceItems, useItemsInFlight, useKitchenTickets, usePins, type AdvanceItems } from './hooks'
import {
  canAdvanceOnPass,
  canFireFromPass,
  doneTickets,
  isFinished,
  isHeldOnly,
  isInDoneSection,
  needsDish,
  orderForDisplay,
  showsAllDay,
  summariseDishes,
} from './rules'
import {
  choiceLabel,
  choiceOptions,
  choiceToView,
  defaultChoice,
  readChoice,
  resolveChoice,
  writeChoice,
  type ChoiceOptions,
  type DisplayMode,
  type StationChoice,
} from './station-choice'
import { useFullScreen } from './useFullScreen'

const ALL_DAY_STORAGE_KEY = 'restaurantos.kitchen-display.all-day'

/** Null until someone opens or collapses the panel on this device. */
function readAllDayOpen(): boolean | null {
  try {
    const stored = localStorage.getItem(ALL_DAY_STORAGE_KEY)
    return stored === null ? null : stored === 'open'
  } catch {
    return null
  }
}

/**
 * The Kitchen Display: one station's tickets, or a pass for a station type (or, for Managers,
 * every station). Each ticket holds only the items for what's on screen, never the whole order.
 * Finished tickets stay until the order is closed: at the end of a pass, or in a station's Done section.
 * Pinned ones come first and stay there, finished or not, until they are unpinned or the order ends.
 * Compact, so a full service fits on one screen, and still readable from about a metre away.
 */
export function KitchenDisplayPage({ mode }: { mode: DisplayMode }) {
  useDocumentTitle(mode === 'bar' ? 'Bar' : 'Kitchen Display')
  const { role } = useSession()
  const stations = useActiveStations()
  const [stored, setStored] = useState<StationChoice | null>(() => readChoice(mode))

  const options = useMemo(() => choiceOptions(role, stations.active), [role, stations.active])
  const fallback = stations.isSuccess ? defaultChoice(mode, role, stations.active) : null
  const choice = stations.isSuccess ? resolveChoice(stored, mode, role, stations.active) : null
  const view = choice ? choiceToView(choice) : null
  const label = choice ? choiceLabel(choice, role, stations.active) : ''
  const passType = view?.kind === 'pass' ? view.type : null

  useHubGroup(view)
  const tickets = useKitchenTickets(view, { onForbidden: leaveForbiddenView })
  const advance = useAdvanceItems()
  const inFlight = useItemsInFlight()
  const { pinned, toggle: togglePin } = usePins(choice ?? '', tickets.data, tickets.dataUpdatedAt)
  const now = useNow(5_000)
  const fullScreen = useFullScreen()
  // Narrower screens need the width for the tickets, so there the panel starts collapsed.
  const wide = useMediaQuery('(width >= 96rem)')
  const [allDayChoice, setAllDayChoice] = useState(readAllDayOpen)
  const allDayOpen = allDayChoice ?? wide
  const allDayBeside = wide && allDayOpen
  const [pickedDish, setPickedDish] = useState<string | null>(null)

  // A remembered value this role may no longer open (say, the old all-stations "pass" on a cook's
  // tablet) has already been replaced by the default above; store the replacement.
  useEffect(() => {
    if (choice && choice !== stored) writeChoice(mode, choice)
  }, [choice, stored, mode])

  // The API refused this screen for the role (403): say why and go back to the role's default.
  // If the default itself is refused, the error stays on screen instead.
  function leaveForbiddenView(error: ApiError) {
    if (!fallback || choice === fallback) return
    toast.error('That screen isn’t available for your role', { description: getErrorMessage(error) })
    choose(fallback)
  }
  const forbidden = tickets.error instanceof ApiError && tickets.error.status === 403

  function choose(next: StationChoice) {
    setStored(next)
    writeChoice(mode, next)
  }

  function toggleAllDay() {
    setAllDayChoice(!allDayOpen)
    setPickedDish(null)
    try {
      localStorage.setItem(ALL_DAY_STORAGE_KEY, allDayOpen ? 'collapsed' : 'open')
    } catch {
      // Storage can be unavailable; the choice then lasts for this visit only.
    }
  }

  function run(ticket: KitchenTicket, change: Omit<AdvanceItems, 'orderId'>) {
    const where = ticket.tableNumber !== null ? `table ${ticket.tableNumber}` : `order #${ticket.orderNumber}`
    const lines = ticket.items.filter((i) => i.itemIds.some((id) => change.itemIds.includes(id)))
    const single = lines.length === 1 ? lines[0] : undefined
    const failure =
      change.action === 'undo-ready'
        ? `Couldn't undo ${single?.name ?? where}`
        : single
          ? `Couldn't ${change.action === 'start' ? 'start' : 'mark ready'} ${single.name}`
          : `Couldn't bump ${where}`
    advance.mutateAsync({ orderId: ticket.orderId, ...change }).catch((error: unknown) => notifyOrderError(error, failure))
  }

  const screen = view?.kind ?? 'station'
  const all = useMemo(() => orderForDisplay(tickets.data ?? [], screen, pinned), [tickets.data, screen, pinned])
  const done = useMemo(() => doneTickets(all, screen, pinned), [all, screen, pinned])
  const list = useMemo(() => all.filter((t) => !isInDoneSection(t, screen, pinned)), [all, screen, pinned])
  const summary = useMemo(() => summariseDishes(list, passType), [list, passType])
  const picked = pickedDish !== null ? list.filter((t) => needsDish(t, pickedDish)) : []
  // Made everywhere: forgotten, so it doesn't light up again when someone orders it later.
  if (pickedDish !== null && picked.length === 0) setPickedDish(null)
  const onHold = list.filter((t) => isHeldOnly(t, screen)).length
  const finished = list.filter((t) => isFinished(t, screen)).length
  const cooking = list.length - onHold - finished
  const withAllDay = view !== null && showsAllDay(view) && list.length > 0
  const choiceCount = options.stations.length + options.overviews.length

  const ticketList = (
    <TicketColumns tickets={list} label={`Tickets at ${label}, pinned first, then oldest first`}>
      {(ticket) => {
        const marks: TicketMarks = {
          pinned: pinned.has(ticket.orderId),
          onTogglePin: () => togglePin(ticket.orderId),
          picked: picked.includes(ticket),
        }
        const onAdvance = (itemIds: string[], action: AdvanceItems['action']) => run(ticket, { itemIds, action })
        return view?.kind === 'pass' ? (
          <PassTicket
            ticket={ticket}
            type={passType}
            now={now}
            canAdvance={canAdvanceOnPass(role, passType)}
            canFire={canFireFromPass(role, passType)}
            inFlight={inFlight}
            onAdvance={onAdvance}
            {...marks}
          />
        ) : (
          <StationTicket ticket={ticket} now={now} inFlight={inFlight} onAdvance={onAdvance} {...marks} />
        )
      }}
    </TicketColumns>
  )

  const allDay = {
    summary,
    onToggle: toggleAllDay,
    picked: pickedDish,
    onPick: (dish: string) => setPickedDish(dish === pickedDish ? null : dish),
  }

  return (
    <div className="space-y-3">
      <header className="flex flex-wrap items-center gap-x-3 gap-y-2">
        {stations.isSuccess && choiceCount <= 1 ? (
          // One screen to choose from (a Bar user with no bar station): no picker, just its name.
          <h1 className="text-xl font-semibold">{label}</h1>
        ) : (
          <StationPicker
            options={options}
            value={choice}
            onChange={choose}
            disabled={!stations.isSuccess}
            label={mode === 'bar' ? 'Bar screen' : 'Kitchen Display screen'}
          />
        )}
        {tickets.isSuccess && (
          <p className="text-base font-medium tabular-nums" aria-live="polite">
            {cooking} {cooking === 1 ? 'ticket' : 'tickets'}
            {onHold > 0 && <span className="text-muted-foreground"> · {onHold} on hold</span>}
            {finished > 0 && (
              <span className="text-muted-foreground">
                {' '}
                · {finished} {screen === 'station' ? 'done' : 'served'}
              </span>
            )}
          </p>
        )}
        <div className="ml-auto flex items-center gap-2">
          {fullScreen.active && <ConnectionStatus large />}
          <Button variant="outline" onClick={fullScreen.toggle} aria-pressed={fullScreen.active}>
            {fullScreen.active ? <Minimize aria-hidden="true" /> : <Maximize aria-hidden="true" />}
            {fullScreen.active ? 'Exit full screen' : 'Full screen'}
          </Button>
        </div>
      </header>

      {stations.isError ? (
        <EmptyState
          icon={CircleAlert}
          title="Couldn’t load stations"
          description={getErrorMessage(stations.error)}
          action={
            <Button variant="outline" onClick={() => void stations.refetch()}>
              <RefreshCw aria-hidden="true" />
              Try again
            </Button>
          }
        />
      ) : !view || tickets.isPending ? (
        <div className={cn(TICKET_COLUMNS, 'gap-y-2.5')} role="status" aria-label="Loading tickets">
          {Array.from({ length: 4 }, (_, i) => (
            <Skeleton key={i} className="h-44 rounded-md" />
          ))}
        </div>
      ) : tickets.isError ? (
        <EmptyState
          icon={CircleAlert}
          title={forbidden ? 'Not available for your role' : 'Couldn’t load tickets'}
          description={getErrorMessage(tickets.error)}
          action={
            !forbidden && (
              <Button variant="outline" onClick={() => void tickets.refetch()}>
                <RefreshCw aria-hidden="true" />
                Try again
              </Button>
            )
          }
        />
      ) : list.length === 0 ? (
        <div className="grid place-items-center rounded-md border border-dashed border-border-strong px-6 py-24 text-center">
          <p className="text-2xl font-semibold">No open tickets</p>
          {label && <p className="mt-1 text-lg text-muted-foreground">Nothing waiting at {label}.</p>}
        </div>
      ) : withAllDay ? (
        <div className={cn('grid gap-2.5', allDayBeside && 'grid-cols-[minmax(0,1fr)_14rem]')}>
          {!allDayBeside && <AllDayPanel placement="top" open={allDayOpen} {...allDay} />}
          {ticketList}
          {allDayBeside && <AllDayPanel placement="side" open {...allDay} />}
        </div>
      ) : (
        ticketList
      )}

      {tickets.isSuccess && done.length > 0 && (
        <DoneSection
          tickets={done}
          now={now}
          inFlight={inFlight}
          onAdvance={(ticket, itemIds, action) => run(ticket, { itemIds, action })}
          onPin={togglePin}
        />
      )}
    </div>
  )
}

function StationPicker({
  options,
  value,
  onChange,
  disabled,
  label,
}: {
  options: ChoiceOptions
  value: StationChoice | null
  onChange: (choice: StationChoice) => void
  disabled: boolean
  label: string
}) {
  return (
    <Select value={value ?? ''} onValueChange={onChange} disabled={disabled}>
      <SelectTrigger aria-label={label} className="w-auto min-w-52 text-base font-semibold">
        <SelectValue placeholder="Loading stations…" />
      </SelectTrigger>
      <SelectContent>
        {options.stations.map((station) => {
          const Icon = STATION_ICONS[station.type]
          return (
            <SelectItem key={station.id} value={station.id} className="text-base">
              <span className="flex items-center gap-2">
                <Icon className="size-4 text-muted-foreground" aria-hidden="true" />
                {station.name}
              </span>
            </SelectItem>
          )
        })}
        {options.stations.length > 0 && options.overviews.length > 0 && <SelectSeparator />}
        {options.overviews.map((overview) => (
          <SelectItem key={overview.value} value={overview.value} className="text-base">
            {overview.label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}
