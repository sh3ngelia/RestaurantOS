import { useId, useState, type FormEvent } from 'react'
import { RadioGroup } from 'radix-ui'
import { LoaderCircle, Trash2 } from 'lucide-react'
import { toast } from 'sonner'

import { ALLERGENS, type MenuItem, type MenuItemOptionGroup } from '@/api/menu'
import type { Order, OrderItem } from '@/api/orders'
import { AllergenBadges } from '@/components/AllergenBadges'
import { FormAlert, FormField } from '@/components/FormField'
import { QuantityStepper } from '@/components/QuantityStepper'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { useMenuItems } from '@/features/menu/hooks'
import { useStations } from '@/features/stations/hooks'
import { STATION_ICONS } from '@/features/stations/icons'
import { useFormState } from '@/hooks/useFormState'
import { filterChipClass } from '@/lib/controls'
import { formatPrice } from '@/lib/format'
import { fieldDescribedBy, focusById } from '@/lib/forms'
import { courseChoices, defaultCourse, destination } from '../courses'
import { useAddItem, useUpdateItem } from '../hooks'
import { chosenFromMenu, chosenOn, dishTotal, sameChoice, sidesOf, unanswered, type Choice } from '../options'
import { ITEM_LIMITS as LIMITS } from '../rules'
import { OptionPicker } from './OptionPicker'

const FIELDS = ['quantity', 'course', 'seatNumber', 'notes'] as const
type Field = (typeof FIELDS)[number]
type Values = Record<Field, string>

function validate(values: Values): Partial<Record<Field, string>> {
  const errors: Partial<Record<Field, string>> = {}
  const quantity = Number(values.quantity)
  if (!Number.isInteger(quantity) || quantity < 1 || quantity > LIMITS.quantityMax) {
    errors.quantity = `Quantity must be between 1 and ${LIMITS.quantityMax}.`
  }
  const seat = values.seatNumber.trim()
  if (seat && (!/^\d+$/.test(seat) || Number(seat) < 1)) errors.seatNumber = 'Use a seat number from 1 up.'
  if (values.notes.trim().length > LIMITS.notes) errors.notes = `Keep notes under ${LIMITS.notes} characters.`
  return errors
}

/** A dish to add, or an unsent line to change. */
export type SheetTarget = { dish: MenuItem; line?: undefined } | { line: OrderItem; dish?: undefined }

interface ItemSheetProps {
  order: Order
  target: SheetTarget | null
  /** Changes on every pick, so a fresh form mounts even if the sheet is still animating closed. */
  pickId: number
  open: boolean
  onOpenChange: (open: boolean) => void
  onRemove: (line: OrderItem) => void
}

/**
 * Options, quantity, course, seat and notes: for a dish on its way to the order, or a line that has not
 * been sent. A sheet from the bottom on phones, a dialog on wider screens.
 */
export function ItemSheet({ order, target, pickId, open, onOpenChange, onRemove }: ItemSheetProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent closeLabel="Close" className="md:pb-0">
        {target && <ItemForm key={pickId} order={order} target={target} onDone={() => onOpenChange(false)} onRemove={onRemove} />}
      </DialogContent>
    </Dialog>
  )
}

interface ItemFormProps {
  order: Order
  target: SheetTarget
  onDone: () => void
  onRemove: (line: OrderItem) => void
}

function ItemForm({ order, target, onDone, onRemove }: ItemFormProps) {
  const { line } = target
  const item = line ?? target.dish
  const menu = useMenuItems().data
  const menuItemId = line ? line.menuItemId : target.dish.id
  // From the menu, not the pick: a side can sell out while the sheet is open.
  const dish = menu?.find((i) => i.id === menuItemId) ?? target.dish
  const groups = dish?.optionGroups ?? []
  const baseId = useId()
  const id = (field: Field) => `${baseId}-${field}`
  const groupId = (group: MenuItemOptionGroup) => `${baseId}-${group.id}`
  const formErrorId = `${baseId}-form-error`
  const add = useAddItem()
  const update = useUpdateItem()
  const saving = add.isPending || update.isPending
  const StationIcon = STATION_ICONS[item.stationType]
  // The server fires by the station's flag, not by kitchen vs. bar. Unknown until stations load: no hint.
  const station = useStations().data?.find((s) => s.id === item.stationId)
  const firesImmediately = line?.firesImmediately ?? station?.firesImmediately ?? false

  const [startCourse] = useState(line ? destination(order, line) : defaultCourse(order, target.dish))
  const form = useFormState<Field, Values>({
    initialValues: line
      ? { quantity: String(line.quantity), course: String(startCourse), seatNumber: String(line.seatNumber ?? ''), notes: line.notes ?? '' }
      : { quantity: '1', course: String(startCourse), seatNumber: '', notes: '' },
    fields: FIELDS,
    validate,
  })
  const { values } = form
  const quantity = Number(values.quantity) || 1
  // The next course can be fired while the sheet is open.
  const course = Math.max(Number(values.course), order.currentCourse ?? 0)

  const ordered: Choice = line ? chosenOn(order, line) : new Set()
  const [chosen, setChosen] = useState(ordered)
  const [submitted, setSubmitted] = useState(false)
  // An unchanged line keeps the prices it was ordered with, whatever the menu says now.
  const kept = line && sameChoice(chosen, ordered) ? line : undefined
  const picked = chosenFromMenu(dish, chosen)
  const price = kept ? dishTotal(order, kept) / kept.quantity : (line?.unitPrice ?? dish?.price ?? 0) + picked.surcharge
  const contained = [
    ...item.allergens,
    ...(kept ? [...kept.options, ...sidesOf(order, kept)].flatMap((option) => option.allergens) : picked.allergens),
  ]
  const allergens = ALLERGENS.filter((allergen) => contained.includes(allergen))

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving) return
    setSubmitted(true)
    const missing = kept ? undefined : unanswered(groups, chosen)[0]
    if (missing) {
      focusById(groupId(missing))
      return
    }
    const invalid = form.beginSubmit()
    if (invalid) {
      focusById(id(invalid))
      return
    }

    const input = {
      quantity,
      course,
      seatNumber: values.seatNumber.trim() ? Number(values.seatNumber) : null,
      notes: values.notes.trim() || null,
      optionIds: kept ? undefined : picked.ids,
    }
    const onError = (error: unknown) => {
      // A 400 detail such as "Khinkali is not available right now." lands in the form alert.
      const field = form.applyServerError(error)
      focusById(field ? id(field) : formErrorId)
    }

    if (line) {
      update.mutate({ orderId: order.id, itemId: line.id, input }, { onSuccess: onDone, onError })
      return
    }
    add.mutate(
      { orderId: order.id, input: { menuItemId: item.id, ...input } },
      {
        onSuccess: () => {
          toast.success(`${quantity} × ${item.name} added`)
          onDone()
        },
        onError,
      },
    )
  }

  return (
    <form noValidate onSubmit={handleSubmit} className="grid gap-4" aria-busy={saving}>
      <DialogHeader>
        <DialogTitle>{item.name}</DialogTitle>
        <DialogDescription className="flex items-center gap-2">
          <span className="tabular-nums">{formatPrice(line?.unitPrice ?? dish?.price ?? 0)}</span>
          <span aria-hidden="true">·</span>
          <StationIcon className="size-3.5" aria-hidden="true" />
          {item.stationName}
        </DialogDescription>
      </DialogHeader>

      <div className="space-y-4">
        <div tabIndex={-1} id={formErrorId} className="outline-none">
          <FormAlert message={form.formError} />
        </div>

        {allergens.length > 0 && (
          <div className="rounded-md border border-status-danger/40 bg-status-danger/5 px-3 py-2.5">
            <p className="mb-1.5 text-xs font-medium text-status-danger">Allergens</p>
            <AllergenBadges allergens={allergens} />
          </div>
        )}

        <OptionPicker groups={groups} chosen={chosen} onChange={setChosen} idFor={groupId} showErrors={submitted && !kept} />

        <div className="flex flex-wrap items-start gap-x-8 gap-y-4">
          <FormField id={id('quantity')} label="Quantity" error={form.errorFor('quantity')}>
            <QuantityStepper
              label={`Quantity of ${item.name}`}
              value={quantity}
              max={LIMITS.quantityMax}
              size="lg"
              onChange={(n) => form.setValue('quantity', String(n))}
            />
          </FormField>

          <FormField id={id('seatNumber')} label="Seat" aside="Optional" error={form.errorFor('seatNumber')} className="w-32">
            <Input
              id={id('seatNumber')}
              inputMode="numeric"
              autoComplete="off"
              placeholder="Any"
              value={values.seatNumber}
              onChange={(e) => form.setValue('seatNumber', e.target.value)}
              onBlur={() => form.touch('seatNumber')}
              className="h-11 tabular-nums"
              aria-invalid={!!form.errorFor('seatNumber')}
              aria-describedby={fieldDescribedBy(id('seatNumber'), { error: form.errorFor('seatNumber') })}
            />
          </FormField>
        </div>

        <FormField
          id={id('course')}
          label="Course"
          error={form.errorFor('course')}
        >
          {firesImmediately ? (
            <p id={id('course')} className="text-sm text-muted-foreground">
              Now. {item.stationName} gets it as soon as you send.
            </p>
          ) : (
            <RadioGroup.Root
              id={id('course')}
              value={String(course)}
              onValueChange={(value) => form.setValue('course', value)}
              aria-labelledby={`${id('course')}-label`}
              aria-describedby={fieldDescribedBy(id('course'), { error: form.errorFor('course') })}
              className="flex flex-wrap gap-1.5"
            >
              {courseChoices(order, line ? [line] : [], startCourse).map((choice) => (
                <RadioGroup.Item key={choice.course} value={String(choice.course)} className={filterChipClass(choice.course === course, 'h-9')}>
                  {choice.label}
                </RadioGroup.Item>
              ))}
            </RadioGroup.Root>
          )}
        </FormField>

        <FormField id={id('notes')} label="Notes" aside="Optional" error={form.errorFor('notes')}>
          <Textarea
            id={id('notes')}
            value={values.notes}
            onChange={(e) => form.setValue('notes', e.target.value)}
            onBlur={() => form.touch('notes')}
            rows={2}
            className="min-h-18"
            placeholder="No onions, sauce on the side."
            aria-invalid={!!form.errorFor('notes')}
            aria-describedby={fieldDescribedBy(id('notes'), { error: form.errorFor('notes') })}
          />
        </FormField>
      </div>

      {/* Kept in sight on wider screens too: a dish with many options is taller than a tablet. */}
      <DialogFooter className="md:sticky md:bottom-0 md:-mx-5 md:border-t md:border-border md:bg-popover md:px-5 md:py-3">
        {line ? (
          <Button
            type="button"
            size="lg"
            variant="outline"
            disabled={saving}
            onClick={() => {
              onRemove(line)
              onDone()
            }}
          >
            <Trash2 aria-hidden="true" />
            Remove
          </Button>
        ) : (
          <Button type="button" variant="outline" onClick={onDone} disabled={saving}>
            Cancel
          </Button>
        )}
        <Button type="submit" size="lg" disabled={saving} aria-busy={saving}>
          {saving && <LoaderCircle className="animate-spin" aria-hidden="true" />}
          {line ? 'Save' : `Add ${quantity}`} · <span className="tabular-nums">{formatPrice(price * quantity)}</span>
        </Button>
      </DialogFooter>
    </form>
  )
}
