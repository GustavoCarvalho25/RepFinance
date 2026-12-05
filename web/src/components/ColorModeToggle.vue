<script setup lang="ts">
import { colorMode, colorModeIcons, colorModeLabels, nextColorMode } from '../utils/colorMode'

/** Cycles Sistema → Claro → Escuro. `menu` draws it like a side-menu link; otherwise a small text button. */
defineProps<{ menu?: boolean; collapsed?: boolean }>()
</script>

<template>
  <button
    type="button"
    :class="menu ? 'nav-link small as-button' : 'p-button p-button-text p-button-sm color-mode'"
    :aria-label="`Aparência: ${colorModeLabels[colorMode]}. Trocar`"
    v-tooltip.right="menu && collapsed ? `Aparência: ${colorModeLabels[colorMode]}` : undefined"
    @click="nextColorMode"
  >
    <i :class="colorModeIcons[colorMode]" aria-hidden="true" />
    <span :class="{ 'nav-label': menu }">Aparência: {{ colorModeLabels[colorMode] }}</span>
  </button>
</template>

<style scoped>
.color-mode {
  display: inline-flex;
  gap: 0.4rem;
  align-items: center;
}
</style>
