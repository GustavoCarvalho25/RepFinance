import type { DashboardExpense, ExpenseCategory, MonthSummary } from '../types/api'

/** Period choices of the dashboard. Every number on the screen refers to the chosen period. */
export type PeriodKind = '6m' | '12m' | 'year' | 'all' | 'custom'

export interface PeriodChoice {
  kind: PeriodKind
  from?: string
  to?: string
}

export interface Period {
  months: MonthSummary[]
  /** The same number of months just before, for honest comparisons ("vs the 12 months before"). */
  previous: MonthSummary[]
  label: string
  comparisonLabel: string
}

/**
 * Picks the months of the period out of the history (oldest first).
 * "year" is the calendar year of the latest month; the comparison is the year before.
 */
export function pickPeriod(history: MonthSummary[], choice: PeriodChoice): Period {
  const n = history.length
  const window = (count: number) => {
    const start = Math.max(0, n - count)
    return { months: history.slice(start), previous: history.slice(Math.max(0, start - count), start) }
  }

  switch (choice.kind) {
    case '6m':
      return { ...window(6), label: 'Últimos 6 meses', comparisonLabel: 'os 6 meses anteriores' }
    case '12m':
      return { ...window(12), label: 'Últimos 12 meses', comparisonLabel: 'os 12 meses anteriores' }
    case 'year': {
      const year = history[n - 1]?.referenceMonth.slice(0, 4) ?? ''
      const previousYear = String(Number(year) - 1)
      return {
        months: history.filter((m) => m.referenceMonth.startsWith(year)),
        previous: history.filter((m) => m.referenceMonth.startsWith(previousYear)),
        label: year,
        comparisonLabel: previousYear,
      }
    }
    case 'custom': {
      const from = choice.from ?? history[0]?.referenceMonth ?? ''
      const to = choice.to ?? history[n - 1]?.referenceMonth ?? ''
      const months = history.filter((m) => m.referenceMonth >= from && m.referenceMonth <= to)
      const start = history.indexOf(months[0]!)
      return {
        months,
        previous: start > 0 ? history.slice(Math.max(0, start - months.length), start) : [],
        label: 'Período escolhido',
        comparisonLabel: `os ${months.length} meses anteriores`,
      }
    }
    default:
      return { months: history, previous: [], label: 'Desde o começo', comparisonLabel: '' }
  }
}

export const sum = (values: number[]) => values.reduce((total, v) => total + v, 0)

/** Total of one category (or of everything) in each month. */
export function amountOf(month: MonthSummary, category: ExpenseCategory | null): number {
  if (!category) return month.totalExpenses
  return month.byCategory.find((c) => c.category === category)?.amount ?? 0
}

/** Relative change, or null when there is nothing to compare with. */
export function change(current: number, before: number | null): number | null {
  if (before === null || before === 0) return null
  return (current - before) / before
}

export interface CategoryShare {
  category: ExpenseCategory
  amount: number
  share: number
  perMonth: number
  change: number | null
}

/** Categories of the period, biggest first, with their share and the change from the previous period. */
export function categoryRanking(period: Period): CategoryShare[] {
  const totals = new Map<ExpenseCategory, number>()
  for (const month of period.months)
    for (const c of month.byCategory) totals.set(c.category, (totals.get(c.category) ?? 0) + c.amount)

  const grandTotal = sum([...totals.values()])
  return [...totals.entries()]
    .map(([category, amount]) => {
      const before = period.previous.length ? sum(period.previous.map((m) => amountOf(m, category))) : null
      return {
        category,
        amount,
        share: grandTotal ? amount / grandTotal : 0,
        perMonth: period.months.length ? amount / period.months.length : 0,
        change: change(amount, before),
      }
    })
    .filter((c) => c.amount > 0)
    .sort((a, b) => b.amount - a.amount)
}

/** Expenses of the period (newest month first), optionally of one category. */
export function expensesOf(expenses: DashboardExpense[], period: Period, category: ExpenseCategory | null) {
  const months = new Set(period.months.map((m) => m.referenceMonth))
  return expenses
    .filter((e) => months.has(e.referenceMonth) && (!category || e.category === category))
    .sort((a, b) => b.referenceMonth.localeCompare(a.referenceMonth) || b.amount - a.amount)
}

/** Month by month of each year (Jan..Dec), to compare seasons: electricity in winter, water in summer. */
export function byYear(history: MonthSummary[], category: ExpenseCategory | null, years = 3) {
  const map = new Map<string, (number | null)[]>()
  for (const month of history) {
    const year = month.referenceMonth.slice(0, 4)
    const index = Number(month.referenceMonth.slice(5, 7)) - 1
    if (!map.has(year)) map.set(year, Array<number | null>(12).fill(null))
    map.get(year)![index] = amountOf(month, category)
  }
  return [...map.entries()].sort(([a], [b]) => a.localeCompare(b)).slice(-years)
}

/** "+12%" / "−8%" */
export function formatChange(value: number): string {
  const percent = Math.round(value * 100)
  return `${percent > 0 ? '+' : percent < 0 ? '−' : ''}${Math.abs(percent)}%`
}
