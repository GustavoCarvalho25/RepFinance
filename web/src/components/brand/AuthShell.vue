<script setup lang="ts">
import { computed } from 'vue'
import DivoLogo from './DivoLogo.vue'

/**
 * Divo's own pages before entering a house: the brand on the left, the form on the right (stacked on phones).
 * A house's invite passes `house`: the left side takes the house's name and colours, and Divo signs small.
 */
const props = defineProps<{ house?: { name: string; primaryColor?: string | null; sidebarColor?: string | null } | null }>()

const sideStyle = computed(() => (props.house?.sidebarColor ? { background: props.house.sidebarColor } : undefined))
const markStyle = computed(() => ({ background: props.house?.primaryColor ?? 'var(--divo-ameixa)' }))
</script>

<template>
  <main class="auth-page">
    <aside v-if="house" class="auth-side is-house" :style="sideStyle" aria-hidden="true">
      <span class="auth-side-house-mark" :style="markStyle">{{ house.name.charAt(0).toUpperCase() }}</span>
      <p class="auth-side-tagline">{{ house.name }}</p>
      <p class="auth-side-text">te convidou para as contas da casa.</p>
      <p class="auth-side-made-with"><DivoLogo variant="mono" /> feito com Divo</p>
    </aside>
    <aside v-else class="auth-side" aria-hidden="true">
      <DivoLogo dark class="auth-side-logo" />
      <!-- The logo's two rings, interlocked: lilás over âmbar at the top, âmbar over lilás at the bottom -->
      <svg class="auth-side-rings" viewBox="0 0 240 160">
        <circle cx="150" cy="80" r="58" fill="none" stroke="var(--divo-ambar)" stroke-width="26" />
        <circle cx="96" cy="80" r="58" fill="none" stroke="var(--divo-lilas)" stroke-width="28" />
        <path d="M160.07 137.12A58 58 0 0 1 99.77 109" fill="none" stroke="var(--divo-ambar)" stroke-width="26" />
      </svg>
      <p class="auth-side-tagline">Dividido e Organizado.</p>
      <p class="auth-side-text">As contas da sua casa, fechadas com praticidade e zelo.</p>
    </aside>
    <div class="auth-main">
      <DivoLogo class="auth-mobile-logo" />
      <slot />
    </div>
  </main>
</template>
