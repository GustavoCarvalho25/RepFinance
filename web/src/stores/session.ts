import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { http, setActiveHouse } from '../api/http'
import type { House, Me } from '../types/api'

const lastHouseKey = 'repfin.lastHouse'

/** The signed-in person, their houses and the house being worked on. */
export const useSession = defineStore('session', () => {
  const me = ref<Me | null>(null)
  const loaded = ref(false)
  const houseId = ref<string | null>(null)

  const houses = computed(() => me.value?.houses ?? [])
  const house = computed<House | null>(() => houses.value.find((h) => h.id === houseId.value) ?? null)

  async function load() {
    try {
      me.value = (await http.get<Me>('/api/auth/me')).data
    } catch {
      me.value = null
    }
    loaded.value = true
  }

  async function login(email: string, password: string) {
    await http.post('/api/auth/login', { email, password })
    await load()
  }

  async function register(name: string, email: string, password: string) {
    return (await http.post<{ status: Me['status'] }>('/api/auth/register', { name, email, password })).data
  }

  async function logout() {
    try {
      await http.post('/api/auth/logout')
    } finally {
      me.value = null
      selectHouse(null)
    }
  }

  async function createHouse(name: string) {
    const created = (await http.post<House>('/api/houses', { name })).data
    await load()
    return created
  }

  async function renameHouse(id: string, name: string) {
    await http.put<House>(`/api/houses/${id}`, { name })
    await load()
  }

  async function changeColors(id: string, primaryColor: string | null, sidebarColor: string | null) {
    await http.put<House>(`/api/houses/${id}/colors`, { primaryColor, sidebarColor })
    await load()
  }

  async function setPix(id: string, key: string | null, receiverName: string | null, city: string | null) {
    await http.put<House>(`/api/houses/${id}/pix`, { key, receiverName, city })
    await load()
  }

  function selectHouse(id: string | null) {
    houseId.value = id
    setActiveHouse(id)
    try {
      if (id) localStorage.setItem(lastHouseKey, id)
    } catch {
      /* not remembered */
    }
  }

  /** The house to open after signing in: the last one used, or the first. */
  function preferredHouseId(): string | null {
    let last: string | null = null
    try {
      last = localStorage.getItem(lastHouseKey)
    } catch {
      /* storage unavailable */
    }
    const mine = houses.value.filter((h) => h.role !== null)
    return houses.value.find((h) => h.id === last)?.id ?? mine[0]?.id ?? null
  }

  function clear() {
    me.value = null
    selectHouse(null)
  }

  return { me, loaded, houses, house, houseId, load, login, register, logout, createHouse, renameHouse, changeColors, setPix, selectHouse, preferredHouseId, clear }
})
