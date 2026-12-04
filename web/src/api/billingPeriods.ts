import { fileForm, http } from './http'
import type { AdjustmentType, BankStatement, BillingPeriod, BillingPeriodSummary, ExpenseCategory, RentSplitRule, BillsSplitRule } from '../types/api'

export interface ExpenseInput {
  category: ExpenseCategory
  description: string
  amount: number
  paidByResidentId: string | null
  externalReference?: string | null
  recurringExpenseId?: string | null
}

export interface AdjustmentInput {
  residentId: string
  type: AdjustmentType
  amount: number
  reason: string
}

const path = (month: string) => `/api/billing-periods/${month}`

// Every change returns the whole billing period, so the screen just replaces what it shows.
export const billingPeriodsApi = {
  async list() {
    return (await http.get<BillingPeriodSummary[]>('/api/billing-periods')).data
  },
  async get(month: string) {
    return (await http.get<BillingPeriod>(path(month))).data
  },
  async open(referenceMonth: string) {
    return (await http.post<BillingPeriod>('/api/billing-periods', { referenceMonth })).data
  },
  async remove(month: string) {
    await http.delete(path(month))
  },
  async bringRecurring(month: string) {
    return (await http.post<BillingPeriod>(`${path(month)}/recurring-expenses`)).data
  },
  async updateSettings(month: string, settings: { sharedAreaPercent: number; kittyPerResident: number; rentRule: RentSplitRule; billsRule: BillsSplitRule }) {
    return (await http.put<BillingPeriod>(`${path(month)}/settings`, settings)).data
  },
  async setOccupancySplit(month: string, residentId: string, fixedAmount: number | null, weight: number | null) {
    return (await http.put<BillingPeriod>(`${path(month)}/occupancies/${residentId}/split`, { fixedAmount, weight })).data
  },
  async assignResident(month: string, residentId: string, roomId: string) {
    return (await http.post<BillingPeriod>(`${path(month)}/occupancies`, { residentId, roomId })).data
  },
  async unassignResident(month: string, residentId: string) {
    return (await http.delete<BillingPeriod>(`${path(month)}/occupancies/${residentId}`)).data
  },
  async addExpense(month: string, expense: ExpenseInput) {
    return (await http.post<BillingPeriod>(`${path(month)}/expenses`, expense)).data
  },
  async addExpenses(month: string, expenses: ExpenseInput[]) {
    return (await http.post<BillingPeriod>(`${path(month)}/expenses/batch`, expenses)).data
  },
  async updateExpense(month: string, expenseId: string, expense: ExpenseInput) {
    return (await http.put<BillingPeriod>(`${path(month)}/expenses/${expenseId}`, expense)).data
  },
  async removeExpense(month: string, expenseId: string) {
    return (await http.delete<BillingPeriod>(`${path(month)}/expenses/${expenseId}`)).data
  },
  async fillPending(month: string, recurringExpenseId: string, amount: number, saveAsDefault: boolean) {
    return (await http.post<BillingPeriod>(`${path(month)}/pending-expenses/${recurringExpenseId}`, { amount, saveAsDefault })).data
  },
  async dismissPending(month: string, recurringExpenseId: string) {
    return (await http.delete<BillingPeriod>(`${path(month)}/pending-expenses/${recurringExpenseId}`)).data
  },
  async addAdjustment(month: string, adjustment: AdjustmentInput) {
    return (await http.post<BillingPeriod>(`${path(month)}/adjustments`, adjustment)).data
  },
  async removeAdjustment(month: string, adjustmentId: string) {
    return (await http.delete<BillingPeriod>(`${path(month)}/adjustments/${adjustmentId}`)).data
  },
  async publish(month: string) {
    return (await http.post<BillingPeriod>(`${path(month)}/publish`)).data
  },
  async reopen(month: string) {
    return (await http.post<BillingPeriod>(`${path(month)}/reopen`)).data
  },
  async whatsAppMessage(month: string, includePix = false) {
    return (await http.get<string>(`${path(month)}/whatsapp-message`, { responseType: 'text', params: { pix: includePix } })).data
  },
}

export const bankStatementsApi = {
  /** Reads the statement and suggests categories. Nothing is saved. */
  async read(file: File) {
    return (await http.post<BankStatement>('/api/bank-statements', fileForm(file))).data
  },
}
