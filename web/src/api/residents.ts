import { http } from './http'
import type { Resident } from '../types/api'

export const residentsApi = {
  async list(onlyActive = false): Promise<Resident[]> {
    return (await http.get<Resident[]>('/api/residents', { params: { onlyActive } })).data
  },
  async create(name: string): Promise<Resident> {
    return (await http.post<Resident>('/api/residents', { name })).data
  },
  async rename(id: string, name: string): Promise<Resident> {
    return (await http.put<Resident>(`/api/residents/${id}`, { name })).data
  },
  async deactivate(id: string): Promise<Resident> {
    return (await http.post<Resident>(`/api/residents/${id}/deactivate`)).data
  },
  async reactivate(id: string): Promise<Resident> {
    return (await http.post<Resident>(`/api/residents/${id}/reactivate`)).data
  },
}
