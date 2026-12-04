import { palette, updatePrimaryPalette } from '@primeuix/themes'
import { jabuticaba } from '../theme'

/** RepFin's default colours (the jabuticaba purple and the ink of the side menu). */
export const defaultColors = { primary: jabuticaba[600], sidebar: '#1e2340' }

/** Ready-made pairs (main colour + menu) that read well with white text. */
export const colorPresets = [
  { name: 'Jabuticaba', primary: defaultColors.primary, sidebar: defaultColors.sidebar },
  { name: 'Mata', primary: '#1e7a4f', sidebar: '#10261c' },
  { name: 'Oceano', primary: '#1c6db0', sidebar: '#0f2236' },
  { name: 'Terracota', primary: '#b4462b', sidebar: '#2a1712' },
  { name: 'Vinho', primary: '#8c1d40', sidebar: '#240c15' },
  { name: 'Grafite', primary: '#3f4a5a', sidebar: '#161a20' },
]

/**
 * Paints the screens with a house's colours (or RepFin's). PrimeVue gets a whole palette generated from one
 * colour (buttons, highlights, focus); our own CSS reads the variables set here.
 */
export function applyBranding(primary?: string | null, sidebar?: string | null) {
  const scale: Record<string, string> = primary ? { ...(palette(primary) as Record<string, string>), 600: primary } : { ...jabuticaba }
  updatePrimaryPalette(scale)

  const root = document.documentElement.style
  root.setProperty('--jabuticaba', scale[600] ?? defaultColors.primary)
  root.setProperty('--jabuticaba-soft', scale[50] ?? jabuticaba[50])
  root.setProperty('--nav-accent', scale[300] ?? jabuticaba[300])
  root.setProperty('--sidebar', sidebar ?? defaultColors.sidebar)
}

/** WCAG contrast between a colour and white text (4.5 or more reads well). */
export function contrastWithWhite(hex: string): number {
  const channel = (i: number) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
  }
  const luminance = 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5)
  return 1.05 / (luminance + 0.05)
}

export const isHexColor = (value: string) => /^#[0-9a-fA-F]{6}$/.test(value)
