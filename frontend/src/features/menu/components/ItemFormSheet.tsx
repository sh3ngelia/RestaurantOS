import { useId, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { LoaderCircle } from 'lucide-react'
import { toast } from 'sonner'

import { ApiError } from '@/api/errors'
import type { Allergen, MenuCategory, MenuItem } from '@/api/menu'
import type { Station } from '@/api/stations'
import { FormAlert, FormField } from '@/components/FormField'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Sheet, SheetContent, SheetDescription, SheetFooter, SheetHeader, SheetTitle } from '@/components/ui/sheet'
import { Textarea } from '@/components/ui/textarea'
import { useFormState } from '@/hooks/useFormState'
import { fieldDescribedBy, focusById } from '@/lib/forms'
import { formatPrice } from '@/lib/format'
import { notifyMenuError, useSaveItem } from '../hooks'
import { useStations } from '@/features/stations/hooks'
import { STATION_ICONS } from '@/features/stations/icons'
import {
  ITEM_FIELDS,
  ITEM_LIMITS,
  itemFormValues,
  toItemInput,
  validateItem,
  type ItemField,
} from '../validation'
import { AllergenPicker } from './AllergenPicker'
import { OptionGroupPicker } from './OptionGroupPicker'

interface ItemFormSheetProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** null → create a new item. */
  item: MenuItem | null
  defaultCategoryId?: string
  categories: MenuCategory[]
}

export function ItemFormSheet({ open, onOpenChange, item, defaultCategoryId, categories }: ItemFormSheetProps) {
  // Loaded with the page (not on open), so the form usually mounts with stations ready.
  const stations = useStations()

  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="right" closeLabel="Close item form" className="w-full sm:w-[min(34rem,100vw)]">
        {stations.isPending ? (
          <div role="status" className="flex flex-1 items-center justify-center gap-2 text-sm text-muted-foreground">
            <SheetTitle className="sr-only">{item ? `Edit ${item.name}` : 'New item'}</SheetTitle>
            <SheetDescription className="sr-only">Loading stations</SheetDescription>
            <LoaderCircle className="size-4 animate-spin" aria-hidden="true" />
            Loading…
          </div>
        ) : (
          // Mounted fresh on every open, so the form always starts from the current item.
          <ItemForm
            item={item}
            defaultCategoryId={defaultCategoryId}
            categories={categories}
            stations={stations.data ?? []}
            stationsFailed={stations.isError}
            onDone={() => onOpenChange(false)}
          />
        )}
      </SheetContent>
    </Sheet>
  )
}

function ItemForm({
  item,
  defaultCategoryId,
  categories,
  stations,
  stationsFailed,
  onDone,
}: {
  item: MenuItem | null
  defaultCategoryId?: string
  categories: MenuCategory[]
  stations: Station[]
  stationsFailed: boolean
  onDone: () => void
}) {
  const baseId = useId()
  const id = (field: ItemField) => `${baseId}-${field}`
  const formErrorId = `${baseId}-form-error`
  // Active stations only, in display order. An item already on an inactive station keeps it listed,
  // so the select isn't blank; the server decides whether it may stay there.
  const stationOptions = stations.filter((s) => s.isActive || s.id === item?.stationId)

  const form = useFormState({
    initialValues: itemFormValues(item, {
      categoryId: defaultCategoryId ?? categories[0]?.id,
      stationId: stationOptions[0]?.id,
    }),
    fields: ITEM_FIELDS,
    validate: validateItem,
  })
  const save = useSaveItem()
  const [allergens, setAllergens] = useState<Allergen[]>(() => item?.allergens ?? [])
  const [optionGroupIds, setOptionGroupIds] = useState<string[]>(() => item?.optionGroups.map((g) => g.id) ?? [])
  const { values } = form
  const isEdit = item !== null

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (save.isPending) return
    const invalid = form.beginSubmit()
    if (invalid) {
      focusById(id(invalid))
      return
    }

    save.mutate(
      { id: item?.id, input: toItemInput(values, allergens, optionGroupIds) },
      {
        onSuccess: (saved) => {
          toast.success(isEdit ? 'Changes saved' : 'Added to the menu', {
            description: `${saved.name} · ${saved.categoryName} · ${formatPrice(saved.price)}`,
          })
          onDone()
        },
        onError: (error) => {
          if (error instanceof ApiError && error.status === 404) {
            notifyMenuError(error, "Couldn't save the item")
            onDone()
            return
          }
          const field = form.applyServerError(error)
          focusById(field ? id(field) : formErrorId)
        },
      },
    )
  }

  const descriptionLength = values.description.trim().length

  return (
    <form noValidate onSubmit={handleSubmit} className="flex h-full min-h-0 flex-col" aria-busy={save.isPending}>
      <SheetHeader>
        <SheetTitle>{isEdit ? `Edit ${item.name}` : 'New item'}</SheetTitle>
        <SheetDescription>
          {isEdit ? 'Changes reach every station as soon as you save.' : 'Add a dish or drink to the menu.'}
        </SheetDescription>
      </SheetHeader>

      <div className="flex-1 space-y-5 overflow-y-auto p-6">
        <div tabIndex={-1} id={formErrorId} className="outline-none">
          <FormAlert message={form.formError} />
        </div>

        <FormField id={id('name')} label="Name" error={form.errorFor('name')}>
          <Input
            id={id('name')}
            value={values.name}
            onChange={(e) => form.setValue('name', e.target.value)}
            onBlur={() => form.touch('name')}
            placeholder="e.g. Khinkali"
            autoComplete="off"
            autoFocus={!isEdit}
            aria-invalid={!!form.errorFor('name')}
            aria-describedby={fieldDescribedBy(id('name'), { error: form.errorFor('name') })}
          />
        </FormField>

        <FormField
          id={id('description')}
          label="Description"
          aside={descriptionLength > ITEM_LIMITS.description * 0.8 ? `${descriptionLength}/${ITEM_LIMITS.description}` : 'Optional'}
          error={form.errorFor('description')}
        >
          <Textarea
            id={id('description')}
            value={values.description}
            onChange={(e) => form.setValue('description', e.target.value)}
            onBlur={() => form.touch('description')}
            placeholder="What the guest should know: key ingredients, allergens, how it's served."
            rows={3}
            aria-invalid={!!form.errorFor('description')}
            aria-describedby={fieldDescribedBy(id('description'), { error: form.errorFor('description') })}
          />
        </FormField>

        <FormField id={id('categoryId')} label="Category" error={form.errorFor('categoryId')}>
          <Select
            value={values.categoryId}
            onValueChange={(value) => {
              form.setValue('categoryId', value)
              form.touch('categoryId')
            }}
          >
            <SelectTrigger
              id={id('categoryId')}
              aria-invalid={!!form.errorFor('categoryId')}
              aria-describedby={fieldDescribedBy(id('categoryId'), { error: form.errorFor('categoryId') })}
            >
              <SelectValue placeholder="Choose a category" />
            </SelectTrigger>
            <SelectContent>
              {categories.map((category) => (
                <SelectItem key={category.id} value={category.id}>
                  {category.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>

        <StationField
          id={id('stationId')}
          value={values.stationId}
          onChange={(value) => {
            form.setValue('stationId', value)
            form.touch('stationId')
          }}
          options={stationOptions}
          failed={stationsFailed}
          error={form.errorFor('stationId')}
        />

        <div className="grid gap-5 sm:grid-cols-2">
          <FormField id={id('price')} label="Price" error={form.errorFor('price')}>
            <div className="relative">
              <span className="pointer-events-none absolute inset-y-0 left-3.5 flex items-center text-muted-foreground" aria-hidden="true">
                €
              </span>
              <Input
                id={id('price')}
                inputMode="decimal"
                value={values.price}
                onChange={(e) => form.setValue('price', e.target.value)}
                onBlur={() => form.touch('price')}
                placeholder="0.00"
                autoComplete="off"
                className="pl-8 tabular-nums"
                aria-invalid={!!form.errorFor('price')}
                aria-describedby={fieldDescribedBy(id('price'), { error: form.errorFor('price') })}
              />
            </div>
          </FormField>

          <FormField id={id('preparationTimeInMinutes')} label="Prep time" error={form.errorFor('preparationTimeInMinutes')}>
            <div className="relative">
              <Input
                id={id('preparationTimeInMinutes')}
                inputMode="numeric"
                value={values.preparationTimeInMinutes}
                onChange={(e) => form.setValue('preparationTimeInMinutes', e.target.value)}
                onBlur={() => form.touch('preparationTimeInMinutes')}
                placeholder="15"
                autoComplete="off"
                className="pr-14 tabular-nums"
                aria-invalid={!!form.errorFor('preparationTimeInMinutes')}
                aria-describedby={fieldDescribedBy(id('preparationTimeInMinutes'), {
                  error: form.errorFor('preparationTimeInMinutes'),
                })}
              />
              <span className="pointer-events-none absolute inset-y-0 right-3.5 flex items-center text-sm text-muted-foreground" aria-hidden="true">
                min
              </span>
            </div>
          </FormField>
        </div>

        <AllergenPicker value={allergens} onChange={setAllergens} />

        <OptionGroupPicker value={optionGroupIds} onChange={setOptionGroupIds} />
      </div>

      <SheetFooter>
        <Button type="button" variant="outline" onClick={onDone} disabled={save.isPending}>
          Cancel
        </Button>
        <Button type="submit" disabled={save.isPending} aria-busy={save.isPending}>
          {save.isPending && <LoaderCircle className="animate-spin" aria-hidden="true" />}
          {isEdit ? 'Save changes' : 'Add item'}
        </Button>
      </SheetFooter>
    </form>
  )
}

/** Station select: where the item's tickets go. Shows each station's type icon. */
function StationField({
  id,
  value,
  onChange,
  options,
  failed,
  error,
}: {
  id: string
  value: string
  onChange: (value: string) => void
  options: Station[]
  failed: boolean
  error?: string
}) {
  const empty = !failed && options.length === 0
  const hint = failed ? (
    "Couldn't load stations. Close the form and try again."
  ) : empty ? (
    <>
      No active stations.{' '}
      <Link to="/m/menu/stations" className="underline underline-offset-4 hover:text-foreground">
        Add one under Stations
      </Link>
      .
    </>
  ) : (
    'Where the ticket goes when this is ordered.'
  )

  return (
    <FormField id={id} label="Station" hint={hint} error={error}>
      <Select value={options.some((s) => s.id === value) ? value : ''} onValueChange={onChange} disabled={options.length === 0}>
        <SelectTrigger id={id} aria-invalid={!!error} aria-describedby={fieldDescribedBy(id, { error, hint: true })}>
          <SelectValue placeholder="Choose a station" />
        </SelectTrigger>
        <SelectContent>
          {options.map((station) => {
            const Icon = STATION_ICONS[station.type]
            return (
              <SelectItem key={station.id} value={station.id}>
                <span className="flex items-center gap-2">
                  <Icon className="size-4 text-muted-foreground" aria-hidden="true" />
                  {station.name}
                  {!station.isActive && <span className="text-muted-foreground">(inactive)</span>}
                </span>
              </SelectItem>
            )
          })}
        </SelectContent>
      </Select>
    </FormField>
  )
}
