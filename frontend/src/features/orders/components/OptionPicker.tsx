import { Check } from 'lucide-react'

import type { MenuItemOptionGroup, MenuOption } from '@/api/menu'
import { AllergenBadges } from '@/components/AllergenBadges'
import { FormField } from '@/components/FormField'
import { StatusChip } from '@/components/StatusChip'
import { choiceRule } from '@/features/menu/options'
import { formatPrice } from '@/lib/format'
import { cn } from '@/lib/utils'
import { isFull, toggleOption, unanswered, type Choice } from '../options'

interface OptionPickerProps {
  groups: MenuItemOptionGroup[]
  chosen: Choice
  onChange: (chosen: Choice) => void
  idFor: (group: MenuItemOptionGroup) => string
  /** Points out the groups that still need an answer. */
  showErrors: boolean
}

/** The options of a dish, one block per group. Everything is a tap, so nothing opens a keyboard. */
export function OptionPicker({ groups, chosen, onChange, idFor, showErrors }: OptionPickerProps) {
  const missing = showErrors ? unanswered(groups, chosen) : []

  return groups.map((group) => {
    const id = idFor(group)
    const full = group.maxChoices > 1 && isFull(group, chosen)
    return (
      <FormField
        key={group.id}
        id={id}
        label={group.name}
        aside={choiceRule(group)}
        error={missing.includes(group) ? `Choose ${group.minChoices === 1 ? 'one' : `at least ${group.minChoices}`} to go on.` : undefined}
      >
        <div id={id} role="group" aria-labelledby={`${id}-label`} tabIndex={-1} className="grid grid-cols-2 gap-1.5 outline-none">
          {group.options.map((option) => {
            const selected = chosen.has(option.id)
            return (
              <OptionButton
                key={option.id}
                option={option}
                selected={selected}
                disabled={!selected && (full || !option.isAvailable)}
                onToggle={() => onChange(toggleOption(group, chosen, option.id))}
              />
            )
          })}
        </div>
      </FormField>
    )
  })
}

interface OptionButtonProps {
  option: MenuOption
  selected: boolean
  disabled: boolean
  onToggle: () => void
}

function OptionButton({ option, selected, disabled, onToggle }: OptionButtonProps) {
  const off = !option.isAvailable
  return (
    <button
      type="button"
      aria-pressed={selected}
      disabled={disabled}
      onClick={onToggle}
      className={cn(
        'flex min-h-11 items-center gap-2 rounded-md border px-3 py-1.5 text-left text-sm outline-none select-none',
        'transition-colors duration-150 focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed',
        selected ? 'border-foreground bg-foreground/8 font-medium' : 'border-input bg-sunken enabled:hover:border-border-strong',
        disabled && 'border-dashed text-muted-foreground',
      )}
    >
      <span className="min-w-0 flex-1 leading-snug break-words">
        <span className={cn(off && 'line-through')}>{option.name}</span>
        {option.surcharge > 0 && <span className="block text-xs font-normal text-muted-foreground tabular-nums">+{formatPrice(option.surcharge)}</span>}
        <AllergenBadges allergens={option.allergens} tone="quiet" className="mt-0.5" />
      </span>
      {off ? (
        <StatusChip tone="muted" dashed>
          86’d
        </StatusChip>
      ) : (
        selected && <Check className="size-4 shrink-0" aria-hidden="true" />
      )}
    </button>
  )
}
