import Aura from '@primeuix/themes/aura'
import { definePreset } from '@primeuix/themes'

/**
 * Aura with Divo's Ameixa as the primary. Status colours (paid, owing, refund) keep their own meaning and live in main.css.
 * A house with its own colour replaces the primary at runtime (utils/branding.ts).
 */

/** Divo's Ameixa ("ameixa" in the design system; 600 = #5b2e91, white text 9.4:1). */
export const ameixa = {
  50: '#f6f1fb',
  100: '#ebe0f7',
  200: '#d6c2ef',
  300: '#b897e2',
  400: '#9466cf',
  500: '#7442b0',
  600: '#5b2e91',
  700: '#4a2478',
  800: '#3b1d5f',
  900: '#2e174a',
  950: '#1c0d2e',
}

export const DivoPreset = definePreset(Aura, {
  semantic: {
    primary: ameixa,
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
      // Dark: light buttons with dark text (the house's 300 shade); surfaces come from utils/branding.ts
      dark: {
        primary: {
          color: '{primary.300}',
          contrastColor: '{primary.950}',
          hoverColor: '{primary.200}',
          activeColor: '{primary.100}',
        },
      },
    },
  },
})
