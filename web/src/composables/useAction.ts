import { ref } from 'vue'
import { useToast } from 'primevue/usetoast'
import { errorMessage } from '../api/http'

/**
 * Wraps an API call with a "busy" flag (to disable buttons) and turns errors into toasts.
 * Returns undefined when the call failed, so callers just check the result.
 */
export function useAction() {
  const busy = ref(false)
  const toast = useToast()

  async function run<T>(action: () => Promise<T>, successMessage?: string): Promise<T | undefined> {
    busy.value = true
    try {
      const result = await action()
      if (successMessage) toast.add({ severity: 'success', summary: successMessage, life: 3000 })
      return result
    } catch (error) {
      toast.add({ severity: 'error', summary: 'Não deu certo', detail: errorMessage(error), life: 8000 })
      return undefined
    } finally {
      busy.value = false
    }
  }

  return { busy, run }
}
