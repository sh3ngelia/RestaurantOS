import type {
  Allergen,
  MenuCategory,
  MenuCategoryInput,
  MenuItem,
  MenuItemInput,
  OptionGroup,
  OptionGroupInput,
  VatRate,
} from '@/api/menu'
import { LAST_COURSE } from '@/features/orders/courses'
import { parsePrice, priceInputValue } from '@/lib/format'

/*
 * Client-side rules mirroring the API's FluentValidation validators and EF
 * column limits. They exist for fast feedback; the server remains authoritative
 * and its errors are always shown too.
 */

export const ITEM_LIMITS = { name: 150, description: 1000, prepMin: 1, prepMax: 240 } as const
export const CATEGORY_LIMITS = { name: 100, description: 500 } as const
export const OPTION_LIMITS = { name: 100, options: 30 } as const
// Price is stored as decimal(10,2).
const PRICE_MAX = 99_999_999.99

type Errors<F extends string> = Partial<Record<F, string>>

// ── Items ────────────────────────────────────────────────────────────────────

export const ITEM_FIELDS = [
  'name',
  'description',
  'price',
  'categoryId',
  'stationId',
  'preparationTimeInMinutes',
] as const
export type ItemField = (typeof ITEM_FIELDS)[number]

export interface ItemFormValues {
  name: string
  description: string
  price: string
  categoryId: string
  stationId: string
  preparationTimeInMinutes: string
}

export function itemFormValues(item: MenuItem | null, defaults: { categoryId?: string; stationId?: string } = {}): ItemFormValues {
  return {
    name: item?.name ?? '',
    description: item?.description ?? '',
    price: item ? priceInputValue(item.price) : '',
    categoryId: item?.categoryId ?? defaults.categoryId ?? '',
    stationId: item?.stationId ?? defaults.stationId ?? '',
    preparationTimeInMinutes: item ? String(item.preparationTimeInMinutes) : '',
  }
}

export function validatePrice(input: string): string | undefined {
  if (!input.trim()) return 'Enter a price.'
  if (parsePrice(input) === 0) return 'Price must be greater than zero.'
  return validateAmount(input)
}

function validateAmount(input: string): string | undefined {
  const value = parsePrice(input)
  if (value === null) return 'Enter a price like 12.50.'
  if (value > PRICE_MAX) return 'That price is too high.'
  const decimals = input.replace(',', '.').split('.')[1]?.replace(/\s/g, '') ?? ''
  if (decimals.length > 2) return 'Use at most two decimal places.'
  return undefined
}

export function validateItem(values: ItemFormValues): Errors<ItemField> {
  const errors: Errors<ItemField> = {}
  const name = values.name.trim()
  if (!name) errors.name = 'Item name is required.'
  else if (name.length > ITEM_LIMITS.name) errors.name = `Keep the name under ${ITEM_LIMITS.name} characters.`

  if (values.description.trim().length > ITEM_LIMITS.description) {
    errors.description = `Keep the description under ${ITEM_LIMITS.description} characters.`
  }

  const priceError = validatePrice(values.price)
  if (priceError) errors.price = priceError

  if (!values.categoryId) errors.categoryId = 'Choose a category.'
  if (!values.stationId) errors.stationId = 'Choose a station.'

  const prep = values.preparationTimeInMinutes.trim()
  const minutes = Number(prep)
  if (!prep) errors.preparationTimeInMinutes = 'Enter a preparation time.'
  else if (!Number.isInteger(minutes) || minutes < ITEM_LIMITS.prepMin || minutes > ITEM_LIMITS.prepMax) {
    errors.preparationTimeInMinutes = `Preparation time must be between ${ITEM_LIMITS.prepMin} and ${ITEM_LIMITS.prepMax} minutes.`
  }
  return errors
}

/** Call only after validateItem() passes. Allergens and option groups live outside the string-valued form state. */
export function toItemInput(
  values: ItemFormValues,
  allergens: readonly Allergen[],
  optionGroupIds: readonly string[] | null,
): MenuItemInput {
  return {
    name: values.name.trim(),
    description: values.description.trim() || null,
    price: parsePrice(values.price) ?? 0,
    categoryId: values.categoryId,
    stationId: values.stationId,
    preparationTimeInMinutes: Number(values.preparationTimeInMinutes.trim()),
    allergens: [...allergens],
    optionGroupIds: optionGroupIds && [...optionGroupIds],
  }
}

// ── Categories ───────────────────────────────────────────────────────────────

export const CATEGORY_FIELDS = ['name', 'description', 'displayOrder', 'defaultCourse', 'vatRate'] as const
export type CategoryField = (typeof CATEGORY_FIELDS)[number]

export interface CategoryFormValues {
  name: string
  description: string
  displayOrder: string
  defaultCourse: string
  vatRate: VatRate
}

export function categoryFormValues(category: MenuCategory | null, nextDisplayOrder: number): CategoryFormValues {
  return {
    name: category?.name ?? '',
    description: category?.description ?? '',
    displayOrder: String(category?.displayOrder ?? nextDisplayOrder),
    defaultCourse: String(category?.defaultCourse ?? 1),
    vatRate: category?.vatRate ?? 'Reduced',
  }
}

function validateDisplayOrder(input: string): string | undefined {
  const order = Number(input.trim())
  return !input.trim() || !Number.isInteger(order) || order < 0 ? 'Use a whole number, 0 or higher.' : undefined
}

export function validateCategory(values: CategoryFormValues): Errors<CategoryField> {
  const errors: Errors<CategoryField> = {}
  const name = values.name.trim()
  if (!name) errors.name = 'Category name is required.'
  else if (name.length > CATEGORY_LIMITS.name) errors.name = `Keep the name under ${CATEGORY_LIMITS.name} characters.`

  if (values.description.trim().length > CATEGORY_LIMITS.description) {
    errors.description = `Keep the description under ${CATEGORY_LIMITS.description} characters.`
  }

  const orderError = validateDisplayOrder(values.displayOrder)
  if (orderError) errors.displayOrder = orderError

  const course = Number(values.defaultCourse.trim())
  if (!Number.isInteger(course) || course < 1 || course > LAST_COURSE) errors.defaultCourse = `Use a whole number from 1 to ${LAST_COURSE}.`
  return errors
}

export function toCategoryInput(values: CategoryFormValues): MenuCategoryInput {
  return {
    name: values.name.trim(),
    description: values.description.trim() || null,
    displayOrder: Number(values.displayOrder.trim()),
    defaultCourse: Number(values.defaultCourse.trim()),
    vatRate: values.vatRate,
  }
}

// ── Option groups ────────────────────────────────────────────────────────────

export const GROUP_FIELDS = ['name', 'displayOrder'] as const
export type GroupField = (typeof GROUP_FIELDS)[number]
export type GroupFormValues = Record<GroupField, string>

export function groupFormValues(group: OptionGroup | null, nextDisplayOrder: number): GroupFormValues {
  return { name: group?.name ?? '', displayOrder: String(group?.displayOrder ?? nextDisplayOrder) }
}

export function validateGroup(values: GroupFormValues): Errors<GroupField> {
  const errors: Errors<GroupField> = {}
  const name = values.name.trim()
  if (!name) errors.name = 'Group name is required.'
  else if (name.length > OPTION_LIMITS.name) errors.name = `Keep the name under ${OPTION_LIMITS.name} characters.`

  const orderError = validateDisplayOrder(values.displayOrder)
  if (orderError) errors.displayOrder = orderError
  return errors
}

/** One option while it is being edited: an instruction has a name, a prepared side the menu item it stands for. */
export interface OptionDraft {
  key: string
  id: string | null
  kind: 'instruction' | 'side'
  name: string
  sideMenuItemId: string
  surcharge: string
  allergens: Allergen[]
}

export const newOptionDraft = (kind: OptionDraft['kind']): OptionDraft => ({
  key: crypto.randomUUID(),
  id: null,
  kind,
  name: '',
  sideMenuItemId: '',
  surcharge: '',
  allergens: [],
})

export const optionDrafts = (group: OptionGroup | null): OptionDraft[] =>
  (group?.options ?? []).map((option) => ({
    key: option.id,
    id: option.id,
    kind: option.side ? 'side' : 'instruction',
    name: option.side ? '' : option.name,
    sideMenuItemId: option.side?.menuItemId ?? '',
    surcharge: option.surcharge > 0 ? priceInputValue(option.surcharge) : '',
    allergens: option.side ? [] : option.allergens,
  }))

export interface OptionErrors {
  /** For the name, or the menu item of a side. */
  what?: string
  surcharge?: string
}

export function validateOption(option: OptionDraft, all: readonly OptionDraft[]): OptionErrors {
  const errors: OptionErrors = {}
  const name = option.name.trim()
  if (option.kind === 'side') {
    if (!option.sideMenuItemId) errors.what = 'Choose a menu item.'
  } else if (!name) errors.what = 'Option name is required.'
  else if (name.length > OPTION_LIMITS.name) errors.what = `Keep the name under ${OPTION_LIMITS.name} characters.`

  const same = (other: OptionDraft) =>
    other.kind === option.kind &&
    (option.kind === 'side'
      ? other.sideMenuItemId === option.sideMenuItemId
      : other.name.trim().toLocaleLowerCase() === name.toLocaleLowerCase())
  if (!errors.what && all.some((other) => other.key !== option.key && same(other))) errors.what = 'Already in this group.'

  const surchargeError = option.surcharge.trim() ? validateAmount(option.surcharge) : undefined
  if (surchargeError) errors.surcharge = surchargeError
  return errors
}

export function toGroupInput(
  values: GroupFormValues,
  choices: { minChoices: number; maxChoices: number },
  options: readonly OptionDraft[],
): OptionGroupInput {
  return {
    name: values.name.trim(),
    ...choices,
    displayOrder: Number(values.displayOrder.trim()),
    options: options.map((option) => {
      const side = option.kind === 'side'
      return {
        id: option.id,
        name: side ? null : option.name.trim(),
        surcharge: parsePrice(option.surcharge) ?? 0,
        allergens: side ? [] : option.allergens,
        sideMenuItemId: side ? option.sideMenuItemId : null,
      }
    }),
  }
}
