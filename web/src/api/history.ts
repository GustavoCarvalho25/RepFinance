import { fileForm, http } from './http'
import type {
  CashFlow,
  CashFlowMonthDetail,
  ExpenseCategory,
  ImportAction,
  ImportPreview,
  ImportResult,
  ResidentStay,
} from '../types/api'

export interface ImportChoices {
  names: { name: string; action: ImportAction; residentId?: string | null; newName?: string | null }[]
  categories: { description: string; category: ExpenseCategory }[]
  kittyPerResident: number | null
  kittyFrom: string | null
}

export const historyApi = {
  async residentStays() {
    return (await http.get<ResidentStay[]>('/api/residents/history')).data
  },
  async cashFlow() {
    return (await http.get<CashFlow>('/api/cash-flow')).data
  },
  async cashFlowMonth(month: string) {
    return (await http.get<CashFlowMonthDetail>(`/api/cash-flow/${month}`)).data
  },
  /** Reads the old spreadsheet and shows what would be imported. Nothing is saved. */
  async previewImport(file: File) {
    return (await http.post<ImportPreview>('/api/imports/spreadsheet/preview', fileForm(file))).data
  },
  async importSpreadsheet(file: File, choices: ImportChoices) {
    const form = fileForm(file)
    form.append('request', JSON.stringify(choices))
    return (await http.post<ImportResult>('/api/imports/spreadsheet', form)).data
  },
}
