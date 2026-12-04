import axios, { AxiosError } from 'axios'
import type { ProblemDetails } from '../types/api'

export const http = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? '',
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
