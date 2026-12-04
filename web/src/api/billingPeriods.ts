import { http } from './http'
import type {
  AdjustmentType,
  BillingPeriod,
  BillingPeriodSummary,
  ExpenseCategory,
  Statement,
} from '../types/api'

export interface NewExpense {
  category: ExpenseCategory
  description: string
  amount: number
  paidByResidentId: string | null
}

export interface NewAdjustment {
  residentId: string
  type: AdjustmentType
  amount: number
  reason: string
}

const path = (month: string) => `/api/billing-periods/${month}`

// Every change returns the whole billing period, so the screen just replaces what it shows.
export const billingPeriodsApi = {
  async list(): Promise<BillingPeriodSummary[]> {
    return (await http.get<BillingPeriodSummary[]>('/api/billing-periods')).data
  },
  async get(month: string): Promise<BillingPeriod> {
    return (await http.get<BillingPeriod>(path(month))).data
  },
  async open(referenceMonth: string, copyOccupanciesFromPrevious: boolean): Promise<BillingPeriod> {
    return (await http.post<BillingPeriod>('/api/billing-periods', { referenceMonth, copyOccupanciesFromPrevious })).data
  },
  async assignResident(month: string, residentId: string, roomId: string): Promise<BillingPeriod> {
    return (await http.post<BillingPeriod>(`${path(month)}/occupancies`, { residentId, roomId })).data
  },
  async unassignResident(month: string, residentId: string): Promise<BillingPeriod> {
    return (await http.delete<BillingPeriod>(`${path(month)}/occupancies/${residentId}`)).data
  },
  async addExpense(month: string, expense: NewExpense): Promise<BillingPeriod> {
    return (await http.post<BillingPeriod>(`${path(month)}/expenses`, expense)).data
  },
  async removeExpense(month: string, expenseId: string): Promise<BillingPeriod> {
    return (await http.delete<BillingPeriod>(`${path(month)}/expenses/${expenseId}`)).data
  },
  async addAdjustment(month: string, adjustment: NewAdjustment): Promise<BillingPeriod> {
    return (await http.post<BillingPeriod>(`${path(month)}/adjustments`, adjustment)).data
  },
  async removeAdjustment(month: string, adjustmentId: string): Promise<BillingPeriod> {
    return (await http.delete<BillingPeriod>(`${path(month)}/adjustments/${adjustmentId}`)).data
  },
  async preview(month: string): Promise<Statement[]> {
    return (await http.get<Statement[]>(`${path(month)}/preview`)).data
  },
  async publish(month: string): Promise<BillingPeriod> {
    return (await http.post<BillingPeriod>(`${path(month)}/publish`)).data
  },
  async reopen(month: string): Promise<BillingPeriod> {
    return (await http.post<BillingPeriod>(`${path(month)}/reopen`)).data
  },
  async whatsAppMessage(month: string): Promise<string> {
    return (await http.get<string>(`${path(month)}/whatsapp-message`, { responseType: 'text' })).data
  },
}
