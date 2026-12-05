import { http } from './http'
import type { HouseRole } from '../types/api'

export interface AdminMembership {
  houseId: string
  houseName: string
  role: HouseRole
}

export interface AdminUser {
  id: string
  name: string
  email: string
  status: 'Pending' | 'Active' | 'Blocked'
  isPlatformAdmin: boolean
  createdAt: string
  houses: AdminMembership[]
}

export interface AdminMember {
  userId: string
  name: string
  email: string
  role: HouseRole
}

export interface AdminHouse {
  id: string
  name: string
  slug: string
  createdAt: string
  members: AdminMember[]
  residents: number
  months: number
  latestMonth: string | null
  /** the old VaiDaNada spreadsheet importer is on for this house */
  legacySpreadsheetImport: boolean
}

export interface AdminMonth {
  id: string
  referenceMonth: string
  status: 'Open' | 'Published' | 'Closed'
  residentCount: number
  totalExpenses: number
  /** set when a treasurer deleted it */
  deletedAt: string | null
  deletedBy: string | null
}

export interface AdminOverview {
  houses: number
  users: number
  pendingUsers: number
  blockedUsers: number
}

/** The platform admin's screen: every account and every house. */
export const adminApi = {
  async overview() {
    return (await http.get<AdminOverview>('/api/admin/overview')).data
  },
  async users() {
    return (await http.get<AdminUser[]>('/api/admin/users')).data
  },
  async approve(userId: string) {
    return (await http.post<AdminUser>(`/api/admin/users/${userId}/approve`)).data
  },
  async block(userId: string) {
    return (await http.post<AdminUser>(`/api/admin/users/${userId}/block`)).data
  },
  async resetLink(userId: string) {
    return (await http.post<{ link: string }>(`/api/admin/users/${userId}/reset-link`)).data
  },
  async setPlatformAdmin(userId: string, isPlatformAdmin: boolean) {
    return (await http.put<AdminUser>(`/api/admin/users/${userId}/platform-admin`, { isPlatformAdmin })).data
  },
  async houses() {
    return (await http.get<AdminHouse[]>('/api/admin/houses')).data
  },
  async months(houseId: string) {
    return (await http.get<AdminMonth[]>(`/api/admin/houses/${houseId}/months`)).data
  },
  async restoreMonth(houseId: string, monthId: string) {
    return (await http.post<AdminMonth[]>(`/api/admin/houses/${houseId}/months/${monthId}/restore`)).data
  },
  async eraseMonth(houseId: string, monthId: string) {
    return (await http.delete<AdminMonth[]>(`/api/admin/houses/${houseId}/months/${monthId}`)).data
  },
  async addMember(houseId: string, email: string, role: HouseRole) {
    return (await http.post<AdminHouse>(`/api/admin/houses/${houseId}/members`, { email, role })).data
  },
  async setFeatures(houseId: string, features: { legacySpreadsheetImport: boolean }) {
    return (await http.put<AdminHouse>(`/api/admin/houses/${houseId}/features`, features)).data
  },
  async removeMember(houseId: string, userId: string) {
    return (await http.delete<AdminHouse>(`/api/admin/houses/${houseId}/members/${userId}`)).data
  },
}
