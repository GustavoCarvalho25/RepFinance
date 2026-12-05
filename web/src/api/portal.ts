import { http } from './http'
import type { ExpenseCategory, Portal, Purchase } from '../types/api'

/** What a resident sees and sends (their own bill and purchases). */
export const portalApi = {
  async get() {
    return (await http.get<Portal>('/api/portal')).data
  },
  async sendPurchase(purchase: { description: string; amount: number; purchasedOn: string; category: ExpenseCategory }) {
    return (await http.post<Purchase>('/api/portal/purchases', purchase)).data
  },
  async cancelPurchase(id: string) {
    return (await http.delete<Purchase>(`/api/portal/purchases/${id}`)).data
  },
}

/** The treasurer's view of the purchases residents sent. */
export const purchasesApi = {
  async list() {
    return (await http.get<Purchase[]>('/api/purchases')).data
  },
  /** Back into the expenses of an open month (waiting, or removed by mistake). */
  async include(id: string, month: string) {
    return (await http.post<Purchase>(`/api/purchases/${id}/include`, null, { params: { month } })).data
  },
  async remove(id: string, reason: string | null) {
    return (await http.post<Purchase>(`/api/purchases/${id}/remove`, { reason })).data
  },
}

export interface InviteInfo {
  houseName: string
  /** null for a general house invite */
  residentName: string | null
  usable: boolean
  /** the house's colours, so the invite opens in them (null = Divo's) */
  primaryColor?: string | null
  sidebarColor?: string | null
}

export const invitesApi = {
  /** Treasurer: a 7-day link for one resident. */
  async create(residentId: string) {
    return (await http.post<{ token: string; expiresAt: string }>(`/api/residents/${residentId}/invite`)).data
  },
  /** Treasurer: a 7-day general link to the house; whoever joins waits as a guest until linked to a resident. */
  async createForHouse() {
    return (await http.post<{ token: string; expiresAt: string }>('/api/house-invites')).data
  },
  async info(token: string) {
    return (await http.get<InviteInfo>(`/api/invites/${token}`)).data
  },
  async accept(token: string, email: string, password: string, name: string | null) {
    return (await http.post<{ houseId: string }>(`/api/invites/${token}/accept`, { email, password, name })).data
  },
}

export interface HouseMember {
  userId: string
  name: string
  email: string
  role: 'Treasurer' | 'Resident' | 'Guest'
  residentId: string | null
  residentName: string | null
}

/** Accounts with access to the house, and which resident each one is (treasurer). */
export const membersApi = {
  async list() {
    return (await http.get<HouseMember[]>('/api/members')).data
  },
  /** Hands the treasurer role to someone, or takes it (a house keeps at least one treasurer). */
  async setTreasurer(userId: string, isTreasurer: boolean) {
    return (await http.put<HouseMember[]>(`/api/members/${userId}/treasurer`, { isTreasurer })).data
  },
  async link(residentId: string, userId: string | null) {
    return (await http.put<{ id: string; hasAccess: boolean }>(`/api/residents/${residentId}/account`, { userId })).data
  },
}
