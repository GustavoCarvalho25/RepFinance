import { computed, ref, watch } from 'vue'

/**
 * Light or dark is each person's choice (comfort), not the house's: kept in this browser.
 * "system" follows the phone or computer. The house's theme (its colours) works in both.
 */
export type ColorMode = 'system' | 'light' | 'dark'

const storageKey = 'divo.mode'

function readStored(): ColorMode {
  try {
    const value = localStorage.getItem(storageKey)
    return value === 'light' || value === 'dark' ? value : 'system'
  } catch {
    return 'system'
  }
}

const media = typeof window !== 'undefined' && window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null
const systemDark = ref(media?.matches ?? false)
media?.addEventListener?.('change', (event) => (systemDark.value = event.matches))

export const colorMode = ref<ColorMode>(readStored())
export const isDark = computed(() => colorMode.value === 'dark' || (colorMode.value === 'system' && systemDark.value))

export const colorModeLabels: Record<ColorMode, string> = { system: 'Sistema', light: 'Claro', dark: 'Escuro' }
export const colorModeIcons: Record<ColorMode, string> = { system: 'pi pi-desktop', light: 'pi pi-sun', dark: 'pi pi-moon' }

/** Sistema → Claro → Escuro → Sistema */
export function nextColorMode() {
  const order: ColorMode[] = ['system', 'light', 'dark']
  colorMode.value = order[(order.indexOf(colorMode.value) + 1) % order.length]!
  try {
    localStorage.setItem(storageKey, colorMode.value)
  } catch {
    // private windows may refuse storage: the choice still lasts until the page closes
  }
}

if (typeof document !== 'undefined') {
  watch(isDark, (dark) => document.documentElement.classList.toggle('app-dark', dark), { immediate: true })
}
