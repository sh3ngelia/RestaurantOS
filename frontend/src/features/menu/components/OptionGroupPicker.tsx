import { useId } from 'react'
import { Check } from 'lucide-react'
import { Link } from 'react-router'

import { cn } from '@/lib/utils'
import { useOptionGroups } from '../hooks'
import { choiceRule } from '../options'

/** Which option groups a dish offers. They are shared, so they are made and changed on their own page. */
export function OptionGroupPicker({ value, onChange }: { value: string[]; onChange: (next: string[]) => void }) {
  const legendId = useId()
  const query = useOptionGroups()
  const groups = query.data ?? []

  return (
    <fieldset aria-labelledby={legendId} className="space-y-2">
      <div className="flex items-baseline justify-between gap-3">
        <legend id={legendId} className="text-[13px] leading-none font-medium text-foreground/90">
          Options
        </legend>
        <span className="text-xs text-muted-foreground">{value.length ? `${value.length} selected` : 'None'}</span>
      </div>
      <p className="text-xs text-muted-foreground">
        {query.isError ? "Couldn't load the option groups. The dish keeps the ones it has. " : 'What the waiter asks when someone orders this. '}
        <Link to="/m/menu/options" className="underline underline-offset-4 hover:text-foreground">
          Manage options
        </Link>
      </p>
      <div className="grid gap-1.5">
        {groups.map((group) => {
          const selected = value.includes(group.id)
          return (
            <button
              key={group.id}
              type="button"
              aria-pressed={selected}
              onClick={() => onChange(selected ? value.filter((id) => id !== group.id) : [...value, group.id])}
              className={cn(
                'flex min-h-10 items-center gap-3 rounded-lg border px-3 py-1.5 text-left text-sm outline-none transition-colors duration-150',
                'focus-visible:ring-2 focus-visible:ring-ring',
                selected
                  ? 'border-foreground bg-foreground/8 font-medium'
                  : 'border-input bg-sunken text-muted-foreground hover:border-border-strong hover:text-foreground',
              )}
            >
              <span className="min-w-0 flex-1">
                {group.name}
                <span className="block truncate text-xs font-normal text-muted-foreground">{group.options.map((o) => o.name).join(', ')}</span>
              </span>
              <span className="shrink-0 text-xs font-normal text-muted-foreground">{choiceRule(group)}</span>
              <Check className={cn('size-4 shrink-0', !selected && 'invisible')} aria-hidden="true" />
            </button>
          )
        })}
      </div>
    </fieldset>
  )
}
