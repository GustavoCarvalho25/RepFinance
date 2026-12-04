<script setup lang="ts">
import InputText from 'primevue/inputtext'

/**
 * The text box under a column header. Filters by what the cell SHOWS ("Julho/2026", "R$ 545,08", "Fechado"),
 * not by the raw value, so tables give each row a few text fields ("_month", "_amount"...) to filter on.
 * PrimeVue's "contains" ignores case and accents.
 */
const props = defineProps<{ model: { value: string | null }; apply: () => void }>()

function onInput(event: Event) {
  props.model.value = (event.target as HTMLInputElement).value || null
  props.apply()
}
</script>

<template>
  <InputText :value="model.value ?? ''" type="search" size="small" placeholder="Filtrar" aria-label="Filtrar coluna" fluid @input="onInput" />
</template>
