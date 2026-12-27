import { useDeferredValue, useMemo, useState } from 'react'
import { ListPlus, Pencil, Plus, Search, SearchX, X } from 'lucide-react'

import type { MenuItem } from '@/api/menu'
import { AllergenBadges } from '@/components/AllergenBadges'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { useMenuCategories, useMenuItems } from '@/features/menu/hooks'
import { asksForChoice } from '@/features/menu/options'
import { STATION_ICONS } from '@/features/stations/icons'
import { StatusChip } from '@/components/StatusChip'
import { useTouchLayout } from '@/hooks/useMediaQuery'
import { filterChipClass } from '@/lib/controls'
import { formatPrice } from '@/lib/format'
import { cn } from '@/lib/utils'

const ALL = 'all'

/** Accent- and case-insensitive: "creme" finds "Crème brûlée". */
const normalize = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase()

interface MenuBrowserProps {
  onPick: (item: MenuItem) => void
  /**
   * Phones: rows instead of cards, where a tap adds the dish straight away, unless it asks for a choice.
   * `unsent` says how many of it wait to be sent, and onEdit opens the last of them.
   */
  quick?: { unsent: ReadonlyMap<string, number>; onEdit: (item: MenuItem) => void }
}

export function MenuBrowser({ onPick, quick }: MenuBrowserProps) {
  const categoriesQuery = useMenuCategories()
  const itemsQuery = useMenuItems()
  const [categoryId, setCategoryId] = useState(ALL)
  const [search, setSearch] = useState('')
  const query = normalize(useDeferredValue(search).trim())

  const categories = useMemo(() => categoriesQuery.data ?? [], [categoriesQuery.data])
  const visible = useMemo(() => {
    const items = itemsQuery.data ?? []
    const order = new Map(categories.map((c, i) => [c.id, i]))
    return items
      .filter((i) => (categoryId === ALL || i.categoryId === categoryId) && (!query || normalize(i.name).includes(query)))
      .sort((a, b) => (order.get(a.categoryId) ?? 99) - (order.get(b.categoryId) ?? 99) || a.name.localeCompare(b.name))
  }, [itemsQuery.data, categories, categoryId, query])

  const loading = categoriesQuery.isPending || itemsQuery.isPending

  return (
    <section aria-labelledby="menu-browser-heading" className="space-y-3">
      <h2 id="menu-browser-heading" className="sr-only">
        Menu
      </h2>

      <div className={cn('space-y-3', quick && 'sticky top-[calc(7rem+env(safe-area-inset-top))] z-20 -mx-4 space-y-2 bg-background px-4 pb-2')}>
        <div className="relative">
          <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <label htmlFor="order-menu-search" className="sr-only">
            Search the menu
          </label>
          <Input
            id="order-menu-search"
            type="search"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Escape' && search) {
                e.preventDefault()
                setSearch('')
              }
            }}
            placeholder="Search dishes and drinks"
            autoComplete="off"
            className="pr-10 pl-9 [&::-webkit-search-cancel-button]:hidden"
          />
          {search && (
            <button
              type="button"
              onClick={() => setSearch('')}
              aria-label="Clear search"
              className="absolute top-1/2 right-1 grid size-7 -translate-y-1/2 place-items-center rounded-sm text-muted-foreground outline-none hover:bg-accent hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring touch:right-0 touch:size-11"
            >
              <X className="size-4" aria-hidden="true" />
            </button>
          )}
        </div>

        <div
          role="group"
          aria-label="Categories"
          className={cn(
            'flex gap-1.5 overflow-x-auto py-0.5 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden',
            quick ? '-mx-4 px-4' : '-mx-1 px-1',
          )}
        >
          {[{ id: ALL, name: 'All' }, ...categories].map((category) => {
            const active = category.id === categoryId
            return (
              <button
                key={category.id}
                type="button"
                aria-pressed={active}
                onClick={() => setCategoryId(category.id)}
                className={filterChipClass(active)}
              >
                {category.name}
              </button>
            )
          })}
        </div>
      </div>

      {loading ? (
        <div className={cn('grid gap-2', quick ? 'grid-cols-1' : 'grid-cols-2 lg:grid-cols-3')} role="status" aria-label="Loading the menu">
          {Array.from({ length: 9 }, (_, i) => (
            <Skeleton key={i} className={cn('rounded-md', quick ? 'h-14' : 'h-24')} />
          ))}
        </div>
      ) : visible.length === 0 ? (
        <p className="flex items-center justify-center gap-2 rounded-md border border-dashed border-border-strong px-4 py-8 text-sm text-muted-foreground">
          <SearchX className="size-4" aria-hidden="true" />
          {query ? 'Nothing on the menu matches that.' : 'This category is empty.'}
        </p>
      ) : quick ? (
        <ul className="divide-y divide-border overflow-hidden rounded-md border border-border bg-card">
          {visible.map((item) => (
            <li key={item.id}>
              <MenuRow item={item} unsent={quick.unsent.get(item.id) ?? 0} onAdd={() => onPick(item)} onEdit={() => quick.onEdit(item)} />
            </li>
          ))}
        </ul>
      ) : (
        <ul className="grid grid-cols-2 gap-2 lg:grid-cols-3">
          {visible.map((item) => (
            <li key={item.id}>
              <MenuPick item={item} onPick={onPick} />
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

const pickLabel = (item: MenuItem) =>
  `${item.name}, ${formatPrice(item.price)}${item.isAvailable ? '' : ", 86'd, unavailable"}${
    item.allergens.length ? `. Contains ${item.allergens.join(', ')}` : ''
  }`

interface MenuRowProps {
  item: MenuItem
  /** How many of it are on the order and not sent. */
  unsent: number
  onAdd: () => void
  onEdit: () => void
}

/** A dish on a phone: the whole row adds one, the button beside it changes what was added. */
function MenuRow({ item, unsent, onAdd, onEdit }: MenuRowProps) {
  const off = !item.isAvailable
  const asks = asksForChoice(item)
  const AddIcon = asks ? ListPlus : Plus
  return (
    <div className={cn('flex items-stretch', unsent > 0 && 'bg-status-attention/8')}>
      <button
        type="button"
        onClick={onAdd}
        disabled={off}
        aria-label={`${pickLabel(item)}. ${unsent > 0 ? `${unsent} not sent. ` : ''}${asks ? 'Choose options' : 'Add one'}`}
        className="flex min-h-14 min-w-0 flex-1 items-center gap-3 px-3 py-2 text-left outline-none select-none active:bg-accent focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset disabled:cursor-not-allowed"
      >
        <span className="min-w-0 flex-1">
          <span className={cn('block text-[15px] leading-snug font-medium break-words', off && 'text-muted-foreground line-through')}>
            {item.name}
          </span>
          <AllergenBadges allergens={item.allergens} tone="quiet" className="mt-1" />
        </span>
        {off ? (
          <StatusChip tone="muted" dashed className="shrink-0">
            86’d
          </StatusChip>
        ) : (
          <>
            <span className="shrink-0 text-sm tabular-nums">{formatPrice(item.price)}</span>
            {unsent === 0 && <AddIcon className="size-5 shrink-0 text-primary" aria-hidden="true" />}
          </>
        )}
      </button>
      {unsent > 0 && (
        <button
          type="button"
          onClick={onEdit}
          aria-label={`Change ${item.name}, ${unsent} not sent`}
          className="flex min-w-14 shrink-0 items-center justify-center gap-1 border-l border-border px-2 text-sm font-semibold text-status-attention tabular-nums outline-none active:bg-accent focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset"
        >
          {unsent}×
          <Pencil className="size-4" aria-hidden="true" />
        </button>
      )}
    </div>
  )
}

function MenuPick({ item, onPick }: { item: MenuItem; onPick: (item: MenuItem) => void }) {
  const touchLayout = useTouchLayout()
  const StationIcon = STATION_ICONS[item.stationType]
  const off = !item.isAvailable

  return (
    <button
      type="button"
      onClick={() => onPick(item)}
      disabled={off}
      aria-label={pickLabel(item)}
      className={cn(
        'flex h-full min-h-24 w-full flex-col rounded-md border bg-card p-3 text-left outline-none',
        'transition-colors duration-150 enabled:hover:border-border-strong enabled:hover:bg-accent/40',
        'focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed',
        off ? 'border-dashed border-border-strong bg-transparent' : 'border-border',
      )}
    >
      <span className="flex items-start justify-between gap-2">
        <span
          className={cn(
            'line-clamp-2 text-sm leading-snug font-medium touch:line-clamp-none',
            off && 'text-muted-foreground line-through',
          )}
        >
          {item.name}
        </span>
        <StationIcon className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      </span>
      <span className="mt-auto flex items-end justify-between gap-2 pt-2">
        <AllergenBadges allergens={item.allergens} tone="quiet" max={touchLayout ? undefined : 2} className="min-w-0" />
        {off ? (
          <StatusChip tone="muted" dashed className="shrink-0">
            86’d
          </StatusChip>
        ) : (
          <span className="shrink-0 text-sm font-medium tabular-nums">
            {formatPrice(item.price)}
          </span>
        )}
      </span>
    </button>
  )
}
