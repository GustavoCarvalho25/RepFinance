import type { ExpenseCategory } from '../types/api'

/**
 * One fixed colour per category, so "Luz" is the same colour in every chart and every month.
 * Rent is the darkest (it is the biggest slice); the rest are distinct mid-tones that stay readable on white.
 */
export const categoryColors: Record<ExpenseCategory, string> = {
  Rent: '#3d1c5a',
  Electricity: '#f2a516',
  Water: '#1c7ed6',
  Internet: '#7048e8',
  Housekeeping: '#e64980',
  Groceries: '#2b8a5e',
  Security: '#495057',
  Pet: '#a0522d',
  Subscription: '#15aabf',
  Gas: '#d9480f',
  Maintenance: '#868e96',
  Other: '#adb5bd',
}
