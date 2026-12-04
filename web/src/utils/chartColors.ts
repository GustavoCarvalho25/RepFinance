import type { ExpenseCategory } from '../types/api'
import { jabuticaba } from '../theme'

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

type Shade = 50 | 100 | 200 | 300 | 400 | 500 | 600 | 700 | 800 | 900 | 950

/**
 * A shade of the house's main colour, as PrimeVue currently paints it (it follows the colours the treasurer chose).
 * Read when a chart is drawn, so charts match the rest of the screen.
 */
export function primaryShade(shade: Shade): string {
  const value = typeof document === 'undefined' ? '' : getComputedStyle(document.documentElement).getPropertyValue(`--p-primary-${shade}`).trim()
  return value || jabuticaba[shade]
}

/** Category colour; the rent (the biggest slice) takes the house's dark main shade. */
export function colorOf(category: ExpenseCategory): string {
  return category === 'Rent' ? primaryShade(800) : categoryColors[category]
}

/** "#5b2a86" + 0.08 → "rgba(91, 42, 134, 0.08)" (also accepts colours that are not hex, unchanged). */
export function withAlpha(color: string, alpha: number): string {
  const hex = color.replace('#', '')
  if (!/^[0-9a-f]{6}$/i.test(hex)) return color
  const [r, g, b] = [0, 2, 4].map((i) => parseInt(hex.slice(i, i + 2), 16))
  return `rgba(${r}, ${g}, ${b}, ${alpha})`
}
