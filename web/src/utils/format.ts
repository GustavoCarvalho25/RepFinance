import type { AdjustmentType, BillingPeriodStatus, ExpenseCategory } from '../types/api'

const currencyFormatter = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const dateTimeFormatter = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
const dateFormatter = new Intl.DateTimeFormat('pt-BR', { day: '2-digit', month: '2-digit', timeZone: 'UTC' })

const monthNames = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
]

export function formatCurrency(value: number): string {
  return currencyFormatter.format(value)
}

/** The API stores UTC; the browser shows it in the user's time zone. */
export function formatDateTime(iso: string | null): string {
  return iso ? dateTimeFormatter.format(new Date(iso)) : '—'
}

/** "2026-12-05" (a date without time from the API) → "05/12" */
export function formatDate(isoDate: string | null): string {
  return isoDate ? dateFormatter.format(new Date(`${isoDate}T00:00:00Z`)) : '—'
}

/** Today as "yyyy-MM-dd", the format the API expects for dates. */
export function todayIso(today: Date = new Date()): string {
  const month = String(today.getMonth() + 1).padStart(2, '0')
  const day = String(today.getDate()).padStart(2, '0')
  return `${today.getFullYear()}-${month}-${day}`
}

function parseMonth(referenceMonth: string): { year: number; month: number } {
  const match = /^(\d{4})-(\d{2})$/.exec(referenceMonth)
  if (!match) throw new Error(`Invalid month: ${referenceMonth}`)
  return { year: Number(match[1]), month: Number(match[2]) }
}

function toReferenceMonth(year: number, month: number): string {
  return `${year}-${String(month).padStart(2, '0')}`
}

/** "2026-09" → "Setembro/2026" */
export function formatMonth(referenceMonth: string): string {
  const { year, month } = parseMonth(referenceMonth)
  return `${monthNames[month - 1] ?? referenceMonth}/${year}`
}

/** "2026-09" → "Setembro" */
export function monthName(referenceMonth: string): string {
  const { month } = parseMonth(referenceMonth)
  return monthNames[month - 1] ?? referenceMonth
}

/** "2026-09" → "set/26", for chart axes */
export function shortMonth(referenceMonth: string): string {
  const { year, month } = parseMonth(referenceMonth)
  return `${(monthNames[month - 1] ?? '').slice(0, 3).toLowerCase()}/${String(year).slice(2)}`
}

/** "2026-12" → "2026-11" */
export function previousMonth(referenceMonth: string): string {
  const { year, month } = parseMonth(referenceMonth)
  return month === 1 ? toReferenceMonth(year - 1, 12) : toReferenceMonth(year, month - 1)
}

/** "2026-12" → "2027-01" */
export function nextMonth(referenceMonth: string): string {
  const { year, month } = parseMonth(referenceMonth)
  return month === 12 ? toReferenceMonth(year + 1, 1) : toReferenceMonth(year, month + 1)
}

export function currentMonth(today: Date = new Date()): string {
  return toReferenceMonth(today.getFullYear(), today.getMonth() + 1)
}

export const categoryLabels: Record<ExpenseCategory, string> = {
  Rent: 'Aluguel',
  Internet: 'Internet',
  Electricity: 'Luz',
  Water: 'Água',
  Housekeeping: 'Faxina',
  Security: 'Guardinha',
  Pet: 'Pet',
  Groceries: 'Compras',
  Subscription: 'Assinaturas',
  Gas: 'Gás',
  Maintenance: 'Manutenção',
  Other: 'Outros',
}

export const statusLabels: Record<BillingPeriodStatus, string> = {
  Open: 'Aberto',
  Published: 'Publicado',
  Closed: 'Fechado',
}

/** What each status means in the house's routine. */
export const statusHints: Record<BillingPeriodStatus, string> = {
  Open: 'Juntando as contas',
  Published: 'Aguardando pagamentos',
  Closed: 'Tudo conferido',
}

export const categoryOptions = (Object.keys(categoryLabels) as ExpenseCategory[]).map((value) => ({
  value,
  label: categoryLabels[value],
}))

export const adjustmentLabels: Record<AdjustmentType, string> = {
  Fine: 'Multa',
  Discount: 'Desconto',
}

/** Accepts "12,50" (Brazilian keyboard) as well as "12.50". Returns NaN when it is not a number. */
export function parseAmount(value: string | number): number {
  return typeof value === 'number' ? value : Number(value.trim().replace(',', '.'))
}
