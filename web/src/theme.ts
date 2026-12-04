import Aura from '@primeuix/themes/aura'
import { definePreset } from '@primeuix/themes'

/**
 * Aura with a "jabuticaba" primary: a deep purple that is ours, instead of PrimeVue's default emerald.
 * Status colours (paid, owing, refund) keep their own meaning and live in main.css.
 */
/** RepFin's own palette; a house with its own colour replaces it at runtime (utils/branding.ts). */
export const jabuticaba = {
  50: '#f6f1fa',
  100: '#ebdff4',
  200: '#d6bfe8',
  300: '#b994d6',
  400: '#9665bf',
  500: '#7843a3',
  600: '#5b2a86',
  700: '#4c2370',
  800: '#3d1c5a',
  900: '#2f1646',
  950: '#1d0d2c',
}

export const RepFinancePreset = definePreset(Aura, {
  semantic: {
    primary: jabuticaba,
    colorScheme: {
      light: {
        primary: {
          color: '{primary.600}',
          contrastColor: '#ffffff',
          hoverColor: '{primary.700}',
          activeColor: '{primary.800}',
        },
        highlight: {
          background: '{primary.50}',
          focusBackground: '{primary.100}',
          color: '{primary.700}',
          focusColor: '{primary.800}',
        },
      },
    },
  },
})
