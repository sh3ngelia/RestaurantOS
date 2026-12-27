import { apiRequest } from './client'
import type { Course } from './orders'
import type { StationType } from './stations'

/** The 14 EU allergens (Regulation 1169/2011), in the order the API's Allergen enum declares them. */
export const ALLERGENS = [
  'Gluten',
  'Crustaceans',
  'Eggs',
  'Fish',
  'Peanuts',
  'Soybeans',
  'Milk',
  'Nuts',
  'Celery',
  'Mustard',
  'Sesame',
  'Sulphites',
  'Lupin',
  'Molluscs',
] as const
export type Allergen = (typeof ALLERGENS)[number]

/** Reduced 7% for food, standard 19% for drinks, as in German restaurants since 2026. */
export const VAT_RATES = ['Reduced', 'Standard'] as const
export type VatRate = (typeof VAT_RATES)[number]

export interface MenuCategory {
  id: string
  name: string
  description: string | null
  displayOrder: number
  isActive: boolean
  vatRate: VatRate
  /** The course its items are ordered with unless the waiter picks another. */
  defaultCourse: Course
}

/** Set on an option that is a prepared side: another menu item, made at its own station. */
export interface MenuOptionSide {
  menuItemId: string
  stationId: string
  stationName: string
}

/** An instruction such as "Medium", or a prepared side, whose name, allergens and availability are its menu item's. */
export interface MenuOption {
  id: string
  name: string
  surcharge: number
  allergens: Allergen[]
  isAvailable: boolean
  side: MenuOptionSide | null
}

/** Something to choose with a dish. Required when minChoices is above 0. */
export interface MenuItemOptionGroup {
  id: string
  name: string
  minChoices: number
  maxChoices: number
  options: MenuOption[]
}

export interface OptionGroup extends MenuItemOptionGroup {
  displayOrder: number
  /** Names of the dishes that offer it. */
  usedBy: string[]
}

export interface MenuItem {
  id: string
  name: string
  description: string | null
  price: number
  categoryId: string
  categoryName: string
  /** The category's default course. */
  defaultCourse: Course
  stationId: string
  stationName: string
  stationType: StationType
  isAvailable: boolean
  preparationTimeInMinutes: number
  allergens: Allergen[]
  optionGroups: MenuItemOptionGroup[]
}

export interface MenuCategoryInput {
  name: string
  description: string | null
  displayOrder: number
  vatRate: VatRate
  defaultCourse: Course
}

export interface MenuItemInput {
  name: string
  description: string | null
  price: number
  categoryId: string
  stationId: string
  preparationTimeInMinutes: number
  allergens: Allergen[]
  /** Null keeps the groups the dish has. */
  optionGroupIds: string[] | null
}

/** Options are kept in list order. An option that is already in the group has its id. */
export interface MenuOptionInput {
  id: string | null
  name: string | null
  surcharge: number
  allergens: Allergen[]
  sideMenuItemId: string | null
}

export interface OptionGroupInput {
  name: string
  minChoices: number
  maxChoices: number
  displayOrder: number
  options: MenuOptionInput[]
}

const CATEGORIES = '/api/menu/categories'

/** Responses from before allergens and options carry no lists; treat that as "none". */
function normaliseItem(item: MenuItem): MenuItem {
  return { ...item, allergens: item.allergens ?? [], optionGroups: item.optionGroups ?? [] }
}
const ITEMS = '/api/menu/items'
const OPTION_GROUPS = '/api/menu/option-groups'

export const menuApi = {
  categories: {
    list: (signal?: AbortSignal) => apiRequest<MenuCategory[]>(CATEGORIES, { signal }),
    create: (input: MenuCategoryInput) => apiRequest<MenuCategory>(CATEGORIES, { method: 'POST', body: input }),
    update: (id: string, input: MenuCategoryInput) =>
      apiRequest<MenuCategory>(`${CATEGORIES}/${id}`, { method: 'PUT', body: input }),
    remove: (id: string) => apiRequest<void>(`${CATEGORIES}/${id}`, { method: 'DELETE' }),
  },
  items: {
    list: async (categoryId?: string, signal?: AbortSignal) =>
      (
        await apiRequest<MenuItem[]>(categoryId ? `${ITEMS}?categoryId=${encodeURIComponent(categoryId)}` : ITEMS, { signal })
      ).map(normaliseItem),
    get: async (id: string, signal?: AbortSignal) => normaliseItem(await apiRequest<MenuItem>(`${ITEMS}/${id}`, { signal })),
    create: async (input: MenuItemInput) => normaliseItem(await apiRequest<MenuItem>(ITEMS, { method: 'POST', body: input })),
    update: async (id: string, input: MenuItemInput) =>
      normaliseItem(await apiRequest<MenuItem>(`${ITEMS}/${id}`, { method: 'PUT', body: input })),
    changePrice: async (id: string, newPrice: number) =>
      normaliseItem(await apiRequest<MenuItem>(`${ITEMS}/${id}/price`, { method: 'PATCH', body: { newPrice } })),
    setAvailability: async (id: string, isAvailable: boolean) =>
      normaliseItem(await apiRequest<MenuItem>(`${ITEMS}/${id}/availability`, { method: 'PATCH', body: { isAvailable } })),
    remove: (id: string) => apiRequest<void>(`${ITEMS}/${id}`, { method: 'DELETE' }),
  },
  /** Managers only; everyone else gets the groups with the dishes. */
  optionGroups: {
    list: (signal?: AbortSignal) => apiRequest<OptionGroup[]>(OPTION_GROUPS, { signal }),
    create: (input: OptionGroupInput) => apiRequest<OptionGroup>(OPTION_GROUPS, { method: 'POST', body: input }),
    update: (id: string, input: OptionGroupInput) => apiRequest<OptionGroup>(`${OPTION_GROUPS}/${id}`, { method: 'PUT', body: input }),
    remove: (id: string) => apiRequest<void>(`${OPTION_GROUPS}/${id}`, { method: 'DELETE' }),
  },
}

/** Hierarchical keys so one invalidation can target a whole resource. */
export const menuKeys = {
  all: ['menu'] as const,
  categories: () => [...menuKeys.all, 'categories'] as const,
  items: () => [...menuKeys.all, 'items'] as const,
  itemList: (categoryId?: string) => [...menuKeys.items(), 'list', categoryId ?? 'all'] as const,
  item: (id: string) => [...menuKeys.items(), 'detail', id] as const,
  optionGroups: () => [...menuKeys.all, 'option-groups'] as const,
}
