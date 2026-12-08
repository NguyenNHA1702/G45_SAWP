import type { DishCategory } from '../types/lunch.types';

// Dish categories of the lunch menu (the backend enum DishCategory: 1 Starch ... 5 Dessert).
// Moved here from the old allergens constants when the meal types and allergen tags were removed (OVR-14).

export interface DishCategoryOption {
  value: DishCategory;
  label: string;
  emoji: string;
}

export const DISH_CATEGORY_OPTIONS: DishCategoryOption[] = [
  { value: 1, label: 'Tinh bột (Cơm/Cháo)', emoji: '🍚' },
  { value: 2, label: 'Món mặn chính', emoji: '🍗' },
  { value: 3, label: 'Món rau / Món phụ', emoji: '🥬' },
  { value: 4, label: 'Canh', emoji: '🍲' },
  { value: 5, label: 'Tráng miệng', emoji: '🍌' },
];

// The category used when a value is unknown: "Món mặn chính" (main dish).
const DEFAULT_DISH_CATEGORY_NUMBER = 2;

/** Turns a category from the API (a number or its enum name, e.g. "Soup") into its number (1..5). */
export function normalizeDishCategory(category: DishCategory | string): number {
  if (typeof category === 'number') {
    return category;
  }
  switch (category) {
    case 'Starch':
      return 1;
    case 'MainDish':
      return 2;
    case 'SideDish':
      return 3;
    case 'Soup':
      return 4;
    case 'Dessert':
      return 5;
    default: {
      const parsedNumber = Number(category);
      if (parsedNumber) {
        return parsedNumber;
      }
      return DEFAULT_DISH_CATEGORY_NUMBER;
    }
  }
}

/** The label and emoji of a dish category; an unknown category shows as a main dish. */
export function getDishCategoryInfo(category: DishCategory | string): DishCategoryOption {
  const categoryNumber = normalizeDishCategory(category);
  for (const option of DISH_CATEGORY_OPTIONS) {
    if (option.value === categoryNumber) {
      return option;
    }
  }
  return DISH_CATEGORY_OPTIONS[1];
}
