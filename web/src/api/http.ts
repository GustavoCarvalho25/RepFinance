import axios, { AxiosError } from 'axios'
import type { ProblemDetails } from '../types/api'

export const http = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? '',
  withCredentials: true, // the sign-in cookie goes along (also when the API is on another domain)
})

/**
 * The house the screens are working on. The API modules keep calling "/api/residents"; here it becomes
 * "/api/houses/{id}/residents". Sign-in, the admin screen and the house list itself are not per house.
 */
let activeHouseId: string | null = null
export function setActiveHouse(id: string | null) {
  activeHouseId = id
}

const notPerHouse = /^\/api\/(auth|houses|admin|invites)(\/|\?|$)/

http.interceptors.request.use((config) => {
  // Required by the API on every change: a form on another site cannot send it (protection against CSRF)
  config.headers.set('X-Requested-With', 'XMLHttpRequest')

  const url = config.url ?? ''
  if (activeHouseId && url.startsWith('/api/') && !notPerHouse.test(url)) {
    config.url = `/api/houses/${activeHouseId}/${url.slice('/api/'.length)}`
  }
  return config
})

/** Called when the session expired (401): the router sends the person to the sign-in page. */
let onSignedOut: (() => void) | null = null
export function whenSignedOut(callback: () => void) {
  onSignedOut = callback
}

http.interceptors.response.use(undefined, (error) => {
  const url = String(error?.config?.url ?? '')
  if (error instanceof AxiosError && error.response?.status === 401 && !url.startsWith('/api/auth')) onSignedOut?.()
  return Promise.reject(error)
})

/** Turns any failed request into a message a person can read (uses the API's Problem Details "detail"). */
export function errorMessage(error: unknown): string {
  if (error instanceof AxiosError) {
    if (!error.response) {
      // Render's free tier sleeps after 15 minutes; the first request can time out while it wakes up.
      return 'Não foi possível falar com o servidor. Ele pode estar acordando: tente de novo em alguns segundos.'
    }

    const problem = error.response.data as ProblemDetails | undefined
    if (problem?.detail) return problem.detail
    if (problem?.title) return problem.title
  }

  return 'Erro inesperado.'
}

/** Sends a file as multipart/form-data in the "file" field (what the API endpoints expect). */
export function fileForm(file: File): FormData {
  const form = new FormData()
  form.append('file', file)
  return form
}
