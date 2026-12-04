import type { AdjustmentType, BillingPeriodStatus, ExpenseCategory } from '../types/api'

const currencyFormatter = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const dateTimeFormatter = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })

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
  Housekeeping: 'Faxina (Fátima)',
  Security: 'Guardinha',
  Pet: 'Danada',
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

export const adjustmentLabels: Record<AdjustmentType, string> = {
  Fine: 'Multa',
  Discount: 'Desconto',
}

/** Accepts "12,50" (Brazilian keyboard) as well as "12.50". Returns NaN when it is not a number. */
export function parseAmount(value: string | number): number {
  return typeof value === 'number' ? value : Number(value.trim().replace(',', '.'))
}
