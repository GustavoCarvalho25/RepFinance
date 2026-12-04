import { http } from './http'
import type { Dashboard, ExpenseCategory, ExpenseDescription, ImportRule, RecurringExpense, Resident, Room } from '../types/api'

export interface RecurringExpenseInput {
  description: string
  category: ExpenseCategory
  defaultAmount: number | null
  isActive: boolean
}

export interface ImportRuleInput {
  pattern: string
  category: ExpenseCategory
  description: string | null
  ignore: boolean
}

export interface RoomInput {
  name: string
  score: number
  capacity: number
}

export const residentsApi = {
  async list() {
    return (await http.get<Resident[]>('/api/residents')).data
  },
  async create(name: string) {
    return (await http.post<Resident>('/api/residents', { name })).data
  },
  async update(id: string, name: string, statementName: string | null) {
    return (await http.put<Resident>(`/api/residents/${id}`, { name, statementName })).data
  },
  async deactivate(id: string) {
    return (await http.post<Resident>(`/api/residents/${id}/deactivate`)).data
  },
  async reactivate(id: string) {
    return (await http.post<Resident>(`/api/residents/${id}/reactivate`)).data
  },
}

export const roomsApi = {
  async list() {
    return (await http.get<Room[]>('/api/rooms')).data
  },
  async create(room: RoomInput) {
    return (await http.post<Room>('/api/rooms', room)).data
  },
  async update(id: string, room: RoomInput) {
    return (await http.put<Room>(`/api/rooms/${id}`, room)).data
  },
}

export const recurringExpensesApi = {
  async list() {
    return (await http.get<RecurringExpense[]>('/api/recurring-expenses')).data
  },
  async create(expense: RecurringExpenseInput) {
    return (await http.post<RecurringExpense>('/api/recurring-expenses', expense)).data
  },
  async update(id: string, expense: RecurringExpenseInput) {
    return (await http.put<RecurringExpense>(`/api/recurring-expenses/${id}`, expense)).data
  },
  async remove(id: string) {
    await http.delete(`/api/recurring-expenses/${id}`)
  },
}

export const importRulesApi = {
  async list() {
    return (await http.get<ImportRule[]>('/api/import-rules')).data
  },
  async create(rule: ImportRuleInput) {
    return (await http.post<ImportRule>('/api/import-rules', rule)).data
  },
  async update(id: string, rule: ImportRuleInput) {
    return (await http.put<ImportRule>(`/api/import-rules/${id}`, rule)).data
  },
  async remove(id: string) {
    await http.delete(`/api/import-rules/${id}`)
  },
}

export const dashboardApi = {
  /** months = 0 brings the whole history. */
  async get(months = 12) {
    return (await http.get<Dashboard>('/api/dashboard', { params: { months } })).data
  },
}

export const expenseCatalogApi = {
  async list() {
    return (await http.get<ExpenseDescription[]>('/api/expenses/descriptions')).data
  },
  async recategorize(description: string, from: ExpenseCategory, to: ExpenseCategory) {
    return (await http.put<{ changed: number }>('/api/expenses/category', { description, from, to })).data
  },
}
