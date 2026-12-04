import { http } from './http'
import type { Room } from '../types/api'

export interface RoomInput {
  name: string
  score: number
  capacity: number
}

export const roomsApi = {
  async list(): Promise<Room[]> {
    return (await http.get<Room[]>('/api/rooms')).data
  },
  async create(room: RoomInput): Promise<Room> {
    return (await http.post<Room>('/api/rooms', room)).data
  },
  async update(id: string, room: RoomInput): Promise<Room> {
    return (await http.put<Room>(`/api/rooms/${id}`, room)).data
  },
}
