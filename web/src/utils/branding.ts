import { palette, updatePrimaryPalette, updateSurfacePalette } from '@primeuix/themes'
import { ameixa } from '../theme'
import { isDark } from './colorMode'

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
export function applyBranding(primary?: string | null, sidebar?: string | null, dark = isDark.value) {
  const scale: Record<string, string> = primary ? { ...(palette(primary) as Record<string, string>), 600: primary } : { ...ameixa }
  updatePrimaryPalette(scale)

  const root = document.documentElement.style
  // Solid backgrounds with white text (the cycle card, the house's mark) keep the house's own colour in both modes
  root.setProperty('--brand-strong', scale[600] ?? defaultColors.primary)
  root.setProperty('--nav-accent', primary ? (scale[300] ?? ameixa[300]) : divoAccent)

  if (!dark) {
    for (const name of darkOnly) root.removeProperty(name) // main.css has the light values
    root.setProperty('--brand', scale[600] ?? defaultColors.primary)
    root.setProperty('--brand-soft', scale[50] ?? ameixa[50])
    root.setProperty('--sidebar', sidebar ?? defaultColors.sidebar)
    return
  }

  // Dark: near-black tones of the house's own hue (not grey), light buttons with dark text
  const [hue, saturation] = hexToHsl(primary ?? defaultColors.primary)
  const tint = (lightness: number, sat = Math.min(saturation, 0.38)) => hslToHex(hue, sat, lightness)
  const steps: Record<string, number> = { 50: 0.97, 100: 0.93, 200: 0.85, 300: 0.74, 400: 0.62, 500: 0.46, 600: 0.34, 700: 0.24, 800: 0.17, 900: 0.12, 950: 0.08 }
  const surface = { 0: '#ffffff', ...Object.fromEntries(Object.entries(steps).map(([k, l]) => [k, tint(l)])) }
  // PrimeVue accepts { light, dark } here (only the dark surfaces change), though its type names a single palette
  updateSurfacePalette({ dark: surface } as unknown as Parameters<typeof updateSurfacePalette>[0])

  root.setProperty('--paper', tint(0.08))
  root.setProperty('--surface', tint(0.12))
  root.setProperty('--line', tint(0.24))
  root.setProperty('--ink', tint(0.95, 0.3))
  root.setProperty('--ink-soft', tint(0.74))
  root.setProperty('--brand', scale[300] ?? ameixa[300])
  root.setProperty('--brand-soft', tint(0.2, Math.min(saturation, 0.45)))
  root.setProperty('--sidebar', tint(0.055))
  root.setProperty('--paid', '#5cc994')
  root.setProperty('--owing', '#ff8a5b')
  root.setProperty('--refund', '#6cb2f5')
  root.setProperty('--owing-soft', 'rgb(255 138 91 / 0.12)')
}

/** Set only in dark mode; removed in light so main.css's values return. */
const darkOnly = ['--paper', '--surface', '--line', '--ink', '--ink-soft', '--paid', '--owing', '--refund', '--owing-soft']

function hexToHsl(hex: string): [number, number, number] {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255) as [number, number, number]
  const max = Math.max(r, g, b)
  const min = Math.min(r, g, b)
  const l = (max + min) / 2
  if (max === min) return [0, 0, l]
  const d = max - min
  const s = l > 0.5 ? d / (2 - max - min) : d / (max + min)
  const h = max === r ? (g - b) / d + (g < b ? 6 : 0) : max === g ? (b - r) / d + 2 : (r - g) / d + 4
  return [h * 60, s, l]
}

function hslToHex(h: number, s: number, l: number): string {
  const k = (n: number) => (n + h / 30) % 12
  const a = s * Math.min(l, 1 - l)
  const f = (n: number) => l - a * Math.max(-1, Math.min(k(n) - 3, 9 - k(n), 1))
  return '#' + [0, 8, 4].map((n) => Math.round(f(n) * 255).toString(16).padStart(2, '0')).join('')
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
