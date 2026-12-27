import type { MenuItem, MenuItemOptionGroup } from '@/api/menu'

/** "Choose 1", "Choose 1 to 3", "Optional, up to 3". */
export function choiceRule({ minChoices: min, maxChoices: max }: Pick<MenuItemOptionGroup, 'minChoices' | 'maxChoices'>) {
  if (min === 0) return max === 1 ? 'Optional' : `Optional, up to ${max}`
  return min === max ? `Choose ${min}` : `Choose ${min} to ${max}`
}

/** Has a group that must be answered, so the dish can't be added with one tap. */
export const asksForChoice = (item: MenuItem) => item.optionGroups.some((group) => group.minChoices > 0)
