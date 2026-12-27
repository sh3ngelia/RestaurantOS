import { useId, useState, type FormEvent } from 'react'
import { ArrowDown, ArrowUp, LoaderCircle, Plus, Trash2 } from 'lucide-react'
import { toast } from 'sonner'

import { ApiError } from '@/api/errors'
import type { MenuItem, OptionGroup } from '@/api/menu'
import { FormAlert, FormField } from '@/components/FormField'
import { QuantityStepper } from '@/components/QuantityStepper'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { useFormState } from '@/hooks/useFormState'
import { fieldDescribedBy, focusById } from '@/lib/forms'
import { notifyMenuError, useMenuItems, useSaveOptionGroup } from '../hooks'
import { asksForChoice, choiceRule } from '../options'
import {
  GROUP_FIELDS,
  OPTION_LIMITS,
  groupFormValues,
  newOptionDraft,
  optionDrafts,
  toGroupInput,
  validateGroup,
  validateOption,
  type GroupField,
  type OptionDraft,
  type OptionErrors,
} from '../validation'
import { AllergenPicker } from './AllergenPicker'

interface OptionGroupFormSheetProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** null: create a new group. */
  group: OptionGroup | null
  nextDisplayOrder: number
}

export function OptionGroupFormSheet({ open, onOpenChange, group, nextDisplayOrder }: OptionGroupFormSheetProps) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="right" closeLabel="Close option group form" className="w-full sm:w-[min(38rem,100vw)]">
        <OptionGroupForm group={group} nextDisplayOrder={nextDisplayOrder} onDone={() => onOpenChange(false)} />
      </SheetContent>
    </Sheet>
  )
}

function OptionGroupForm({ group, nextDisplayOrder, onDone }: Omit<OptionGroupFormSheetProps, 'open' | 'onOpenChange'> & { onDone: () => void }) {
  const baseId = useId()
  const id = (field: GroupField | 'min' | 'max') => `${baseId}-${field}`
  const formErrorId = `${baseId}-form-error`
  const isEdit = group !== null
  const save = useSaveOptionGroup()
  const items = useMenuItems().data ?? []

  const form = useFormState({ initialValues: groupFormValues(group, nextDisplayOrder), fields: GROUP_FIELDS, validate: validateGroup })
  const { values } = form
  const [minChoices, setMinChoices] = useState(group?.minChoices ?? 1)
  const [maxChoices, setMaxChoices] = useState(group?.maxChoices ?? 1)
  const [options, setOptions] = useState<OptionDraft[]>(() => (group ? optionDrafts(group) : [newOptionDraft('instruction')]))
  const [submitted, setSubmitted] = useState(false)

  const errorsFor = (option: OptionDraft) => validateOption(option, options)
  const needed = Math.max(1, minChoices)
  const countError = options.length < needed ? `Add at least ${needed} ${needed === 1 ? 'option' : 'options'}.` : undefined

  const change = (key: string, next: Partial<OptionDraft>) =>
    setOptions((current) => current.map((option) => (option.key === key ? { ...option, ...next } : option)))
  const move = (index: number, by: -1 | 1) =>
    setOptions((current) => current.with(index, current[index + by] as OptionDraft).with(index + by, current[index] as OptionDraft))

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (save.isPending) return
    setSubmitted(true)
    const invalid = form.beginSubmit()
    if (invalid) {
      focusById(id(invalid))
      return
    }
    const invalidOption = options.find((option) => Object.keys(errorsFor(option)).length > 0)
    if (invalidOption) {
      focusById(`${invalidOption.key}-${errorsFor(invalidOption).what ? 'what' : 'surcharge'}`)
      return
    }
    if (countError) return

    save.mutate(
      { id: group?.id, input: toGroupInput(values, { minChoices, maxChoices }, options) },
      {
        onSuccess: (saved) => {
          toast.success(isEdit ? 'Changes saved' : 'Group created', { description: `${saved.name} · ${choiceRule(saved)}` })
          onDone()
        },
        onError: (error) => {
          if (error instanceof ApiError && error.status === 404) {
            notifyMenuError(error, "Couldn't save the group")
            onDone()
            return
          }
          const field = form.applyServerError(error)
          focusById(field ? id(field) : formErrorId)
        },
      },
    )
  }

  return (
    <form noValidate onSubmit={handleSubmit} className="flex h-full min-h-0 flex-col" aria-busy={save.isPending}>
      <SheetHeader>
        <SheetTitle>{isEdit ? `Edit ${group.name}` : 'New option group'}</SheetTitle>
        <SheetDescription>
          {group && group.usedBy.length > 0
            ? `Used on ${group.usedBy.join(', ')}. Orders already taken keep their options.`
            : 'Something the waiter asks with a dish, such as Doneness, Sauce or Side.'}
        </SheetDescription>
      </SheetHeader>

      <div className="flex-1 space-y-5 overflow-y-auto p-6">
        <div tabIndex={-1} id={formErrorId} className="outline-none">
          <FormAlert message={form.formError} />
        </div>

        <div className="grid gap-5 sm:grid-cols-[minmax(0,1fr)_9rem]">
          <FormField id={id('name')} label="Name" error={form.errorFor('name')}>
            <Input
              id={id('name')}
              value={values.name}
              onChange={(e) => form.setValue('name', e.target.value)}
              onBlur={() => form.touch('name')}
              placeholder="e.g. Doneness"
              autoComplete="off"
              autoFocus={!isEdit}
              aria-invalid={!!form.errorFor('name')}
              aria-describedby={fieldDescribedBy(id('name'), { error: form.errorFor('name') })}
            />
          </FormField>
          <FormField id={id('displayOrder')} label="Display order" error={form.errorFor('displayOrder')}>
            <Input
              id={id('displayOrder')}
              inputMode="numeric"
              value={values.displayOrder}
              onChange={(e) => form.setValue('displayOrder', e.target.value)}
              onBlur={() => form.touch('displayOrder')}
              autoComplete="off"
              className="tabular-nums"
              aria-invalid={!!form.errorFor('displayOrder')}
              aria-describedby={fieldDescribedBy(id('displayOrder'), { error: form.errorFor('displayOrder') })}
            />
          </FormField>
        </div>

        <div className="space-y-1.5">
          <div className="flex flex-wrap gap-x-8 gap-y-4">
            <FormField id={id('min')} label="Minimum">
              <QuantityStepper
                label="Minimum choices"
                value={minChoices}
                min={0}
                max={OPTION_LIMITS.options}
                onChange={(value) => {
                  setMinChoices(value)
                  setMaxChoices((max) => Math.max(max, value))
                }}
              />
            </FormField>
            <FormField id={id('max')} label="Maximum">
              <QuantityStepper
                label="Maximum choices"
                value={maxChoices}
                max={OPTION_LIMITS.options}
                onChange={(value) => {
                  setMaxChoices(value)
                  setMinChoices((min) => Math.min(min, value))
                }}
              />
            </FormField>
          </div>
          <p className="text-xs text-muted-foreground" aria-live="polite">
            The waiter sees: {choiceRule({ minChoices, maxChoices })}. {minChoices === 0 && 'The dish can be added without asking.'}
          </p>
        </div>

        <fieldset className="space-y-2">
          <legend className="mb-2 text-[13px] leading-none font-medium text-foreground/90">Options</legend>
          <ul className="space-y-2">
            {options.map((option, index) => (
              <li key={option.key}>
                <OptionRow
                  option={option}
                  errors={submitted ? errorsFor(option) : {}}
                  items={items}
                  taken={options.filter((o) => o.key !== option.key).map((o) => o.sideMenuItemId)}
                  onChange={(next) => change(option.key, next)}
                  onRemove={() => setOptions((current) => current.filter((o) => o.key !== option.key))}
                  onMoveUp={index > 0 ? () => move(index, -1) : undefined}
                  onMoveDown={index < options.length - 1 ? () => move(index, 1) : undefined}
                />
              </li>
            ))}
          </ul>
          {submitted && countError && <p className="text-[13px] text-destructive">{countError}</p>}
          <div className="flex flex-wrap gap-2">
            {(['instruction', 'side'] as const).map((kind) => (
              <Button
                key={kind}
                type="button"
                variant="outline"
                size="sm"
                disabled={options.length >= OPTION_LIMITS.options}
                onClick={() => setOptions((current) => [...current, newOptionDraft(kind)])}
              >
                <Plus aria-hidden="true" />
                {kind === 'side' ? 'Prepared side' : 'Instruction'}
              </Button>
            ))}
          </div>
          <p className="text-xs text-muted-foreground">
            An instruction, such as Medium, is made together with the dish. A prepared side is a dish from the menu, made at its own station.
          </p>
        </fieldset>
      </div>

      <SheetFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={save.isPending}>
          Cancel
        </Button>
        <Button type="submit" disabled={save.isPending} aria-busy={save.isPending}>
          {save.isPending && <LoaderCircle className="animate-spin" aria-hidden="true" />}
          {isEdit ? 'Save changes' : 'Create group'}
        </Button>
      </SheetFooter>
    </form>
  )
}

interface OptionRowProps {
  option: OptionDraft
  errors: OptionErrors
  items: MenuItem[]
  /** Menu items that are already a side in this group. */
  taken: string[]
  onChange: (next: Partial<OptionDraft>) => void
  onRemove: () => void
  onMoveUp?: () => void
  onMoveDown?: () => void
}

function OptionRow({ option, errors, items, taken, onChange, onRemove, onMoveUp, onMoveDown }: OptionRowProps) {
  const id = (field: 'what' | 'surcharge') => `${option.key}-${field}`
  const side = items.find((i) => i.id === option.sideMenuItemId)
  const label = (option.kind === 'side' ? side?.name : option.name.trim()) || 'this option'
  // Nobody is asked about the options of a side, so a dish that needs a choice can't be one.
  const sides = items
    .filter((i) => i.id === option.sideMenuItemId || (!asksForChoice(i) && !taken.includes(i.id)))
    .sort((a, b) => a.name.localeCompare(b.name))

  return (
    <div className="space-y-2 rounded-md border border-border bg-card p-3">
      <div className="grid gap-3 sm:grid-cols-[minmax(0,1fr)_8rem]">
        <FormField id={id('what')} label={option.kind === 'side' ? 'Prepared side' : 'Instruction'} error={errors.what}>
          {option.kind === 'side' ? (
            <Select value={option.sideMenuItemId} onValueChange={(sideMenuItemId) => onChange({ sideMenuItemId })}>
              <SelectTrigger id={id('what')} aria-invalid={!!errors.what} aria-describedby={fieldDescribedBy(id('what'), { error: errors.what })}>
                <SelectValue placeholder="Choose a menu item" />
              </SelectTrigger>
              <SelectContent>
                {sides.map((item) => (
                  <SelectItem key={item.id} value={item.id}>
                    {item.name}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          ) : (
            <Input
              id={id('what')}
              value={option.name}
              onChange={(e) => onChange({ name: e.target.value })}
              placeholder="e.g. Medium"
              autoComplete="off"
              aria-invalid={!!errors.what}
              aria-describedby={fieldDescribedBy(id('what'), { error: errors.what })}
            />
          )}
        </FormField>
        <FormField id={id('surcharge')} label="Surcharge" error={errors.surcharge}>
          <div className="relative">
            <span className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-muted-foreground" aria-hidden="true">
              €
            </span>
            <Input
              id={id('surcharge')}
              inputMode="decimal"
              value={option.surcharge}
              onChange={(e) => onChange({ surcharge: e.target.value })}
              placeholder="0.00"
              autoComplete="off"
              className="pl-7 tabular-nums"
              aria-invalid={!!errors.surcharge}
              aria-describedby={fieldDescribedBy(id('surcharge'), { error: errors.surcharge })}
            />
          </div>
        </FormField>
      </div>

      <div className="flex items-center gap-0.5">
        <div className="min-w-0 flex-1">
          {option.kind === 'instruction' ? (
            <Popover>
              <PopoverTrigger asChild>
                <Button type="button" variant="ghost" size="sm" className="-ml-2 max-w-[calc(100%+0.5rem)] text-muted-foreground">
                  <span className="truncate">Allergens: {option.allergens.length > 0 ? option.allergens.join(', ') : 'none'}</span>
                </Button>
              </PopoverTrigger>
              <PopoverContent align="start" className="w-[min(26rem,calc(100vw-2rem))]">
                <AllergenPicker value={option.allergens} onChange={(allergens) => onChange({ allergens })} />
              </PopoverContent>
            </Popover>
          ) : (
            side && (
              <p className="text-xs text-muted-foreground">
                {[side.stationName, ...side.allergens, ...(side.isAvailable ? [] : ['86’d'])].join(' · ')}
              </p>
            )
          )}
        </div>
        <Button type="button" variant="ghost" size="icon-sm" className="text-muted-foreground" disabled={!onMoveUp} onClick={onMoveUp} aria-label={`Move ${label} up`}>
          <ArrowUp aria-hidden="true" />
        </Button>
        <Button type="button" variant="ghost" size="icon-sm" className="text-muted-foreground" disabled={!onMoveDown} onClick={onMoveDown} aria-label={`Move ${label} down`}>
          <ArrowDown aria-hidden="true" />
        </Button>
        <Button
          type="button"
          variant="ghost"
          size="icon-sm"
          className="text-muted-foreground hover:bg-destructive/10 hover:text-destructive"
          onClick={onRemove}
          aria-label={`Remove ${label}`}
        >
          <Trash2 aria-hidden="true" />
        </Button>
      </div>
    </div>
  )
}
