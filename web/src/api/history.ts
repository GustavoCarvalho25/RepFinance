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

export const exportApi = {
  /** Downloads the months laid out like tabs 1, 2 and 4 of the old spreadsheet. */
  async spreadsheet(from: string, to: string) {
    const response = await http.get<Blob>('/api/exports/spreadsheet', { params: { from, to }, responseType: 'blob' })
    const disposition = String(response.headers['content-disposition'] ?? '')
    const name = /filename="?([^";]+)"?/i.exec(disposition)?.[1] ?? `repfinance-${from}.xlsx`
    const url = URL.createObjectURL(response.data)
    const link = document.createElement('a')
    link.href = url
    link.download = name
    document.body.appendChild(link)
    link.click()
    link.remove()
    URL.revokeObjectURL(url)
  },
}
