import { ref } from 'vue'
import { errorMessage } from '../api/http'
import { useNotifications } from '../stores/notifications'

/**
 * Wraps an API call with a "busy" flag (to disable buttons) and turns errors into toasts.
 * Returns undefined when the call failed, so callers just check the result.
 *
 * Difference from useFetch in RefactorScore: the API functions are typed and return data directly;
 * this composable only adds loading + error handling around them.
 */
export function useAction() {
  const busy = ref(false)
  const notifications = useNotifications()

  async function run<T>(action: () => Promise<T>, successMessage?: string): Promise<T | undefined> {
    busy.value = true
    try {
      const result = await action()
      if (successMessage) notifications.success(successMessage)
      return result
    } catch (error) {
      notifications.error(errorMessage(error))
      return undefined
    } finally {
      busy.value = false
    }
  }

  return { busy, run }
}
