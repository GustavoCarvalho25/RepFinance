<script setup lang="ts">
/**
 * The Divo logo: two overlapping rings make the "o" (two people sharing one house; ameixa in front, âmbar behind).
 * - full: the wordmark, for Divo's own pages (sign-in, house list, admin)
 * - mark: the two rings alone
 * - mono: the rings in the current text colour, for "feito com Divo" inside a house, where the house's colours rule
 * The design system "Divo — identidade visual" has the rules.
 * Size comes from the page (main.css sets each place's height); the SVG keeps its proportions.
 */
withDefaults(defineProps<{ variant?: 'full' | 'mark' | 'mono'; dark?: boolean }>(), { variant: 'full', dark: false })
</script>

<template>
  <svg v-if="variant === 'full'" class="divo-logo" :class="{ dark }" viewBox="0 0 208 104" role="img" aria-label="Divo">
    <g class="letters" fill="none" stroke-width="12" stroke-linecap="round" stroke-linejoin="round">
      <circle cx="32" cy="68" r="18" />
      <path d="M50 12v74" />
      <path d="M76 50v36" />
      <path d="M94 50l20 36 20-36" />
    </g>
    <circle class="dot" cx="76" cy="24" r="7" />
    <circle class="back" cx="179" cy="68" r="18" fill="none" stroke-width="10" />
    <circle class="front" cx="165" cy="68" r="18" fill="none" stroke-width="11" />
  </svg>
  <svg v-else class="divo-mark" :class="{ dark, mono: variant === 'mono' }" viewBox="0 0 64 64" role="img" aria-label="Divo">
    <circle class="back" cx="37" cy="32" r="15" fill="none" stroke-width="8" />
    <circle class="front" cx="26" cy="32" r="15" fill="none" stroke-width="9" />
  </svg>
</template>

<style scoped>
.letters {
  stroke: var(--divo-tinta);
}
.dot {
  fill: var(--divo-tinta);
}
.front {
  stroke: var(--divo-ameixa);
}
.back {
  stroke: var(--divo-ambar);
}

.dark .letters {
  stroke: var(--divo-papel);
}
.dark .dot {
  fill: var(--divo-papel);
}
.dark .front {
  stroke: var(--divo-lilas);
}

.mono .front {
  stroke: currentColor;
}
.mono .back {
  stroke: currentColor;
  opacity: 0.5;
}
</style>
