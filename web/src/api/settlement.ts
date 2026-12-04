import { fileForm, http } from './http'
import type { Settlement } from '../types/api'

export interface PaymentInput {
  residentId: string
  amount: number
  paidOn: string
  externalReference?: string | null
  note?: string | null
}

export interface PaidBillInput {
  expenseId: string
  paidOn: string
  paymentReference?: string | null
  paidFromPersonalAccount?: boolean
}

const path = (month: string) => `/api/billing-periods/${month}`

export const settlementApi = {
  async get(month: string) {
    return (await http.get<Settlement>(`${path(month)}/settlement`)).data
  },
  /** Reads the statement and suggests payments and paid bills. Nothing is saved. */
  async reconcile(month: string, file: File) {
    return (await http.post<Settlement>(`${path(month)}/settlement`, fileForm(file))).data
  },
  async apply(month: string, payments: PaymentInput[], paidBills: PaidBillInput[]) {
    return (await http.post<Settlement>(`${path(month)}/settlement/apply`, { payments, paidBills })).data
  },
  async recordPayment(month: string, payment: PaymentInput) {
    return (await http.post<Settlement>(`${path(month)}/payments`, payment)).data
  },
  async removePayment(month: string, paymentId: string) {
    return (await http.delete<Settlement>(`${path(month)}/payments/${paymentId}`)).data
  },
  async markBillPaid(month: string, bill: PaidBillInput) {
    return (await http.post<Settlement>(`${path(month)}/expenses/${bill.expenseId}/paid`, bill)).data
  },
  async markBillUnpaid(month: string, expenseId: string) {
    return (await http.delete<Settlement>(`${path(month)}/expenses/${expenseId}/paid`)).data
  },
  async close(month: string) {
    return (await http.post<Settlement>(`${path(month)}/close`)).data
  },
}
