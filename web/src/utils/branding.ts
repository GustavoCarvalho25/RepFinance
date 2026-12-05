import { palette, updatePrimaryPalette } from '@primeuix/themes'
import { ameixa } from '../theme'

/** Divo's default colours: the Ameixa theme ("ameixa" and "tinta" in the design system). */
export const defaultColors = { primary: ameixa[600], sidebar: '#241634' }

/** Divo's accent ("ambar"): the active menu item when the house keeps Divo's colours. */
export const divoAccent = '#ffb547'

/** Ready-made themes (main colour + menu) that read well with white text; the design system lists them. */
export const colorPresets = [
  { name: 'Ameixa', primary: defaultColors.primary, sidebar: defaultColors.sidebar },
  { name: 'Royal', primary: '#2340b8', sidebar: '#121b45' },
  { name: 'Bebê', primary: '#233a8f', sidebar: '#2f4f86' },
  { name: 'Terracota', primary: '#b4462b', sidebar: '#2a1712' },
  { name: 'Vinho', primary: '#8c1d40', sidebar: '#240c15' },
  { name: 'Grafite', primary: '#3f4a5a', sidebar: '#161a20' },
]

/**
 * Paints the screens with a house's colours (or Divo's). PrimeVue gets a whole palette generated from one
 * colour (buttons, highlights, focus); our own CSS reads the variables set here.
 */
export function applyBranding(primary?: string | null, sidebar?: string | null) {
  const scale: Record<string, string> = primary ? { ...(palette(primary) as Record<string, string>), 600: primary } : { ...ameixa }
  updatePrimaryPalette(scale)

  const root = document.documentElement.style
  root.setProperty('--brand', scale[600] ?? defaultColors.primary)
  root.setProperty('--brand-soft', scale[50] ?? ameixa[50])
  root.setProperty('--nav-accent', primary ? (scale[300] ?? ameixa[300]) : divoAccent)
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
