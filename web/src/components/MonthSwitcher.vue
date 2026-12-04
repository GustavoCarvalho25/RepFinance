<script setup lang="ts">
import { computed } from 'vue'
import Select from 'primevue/select'
import type { BillingPeriodSummary } from '../types/api'
import { formatMonth, statusLabels } from '../utils/format'

const props = defineProps<{ months: BillingPeriodSummary[]; modelValue: string }>()
const emit = defineEmits<{ 'update:modelValue': [month: string] }>()

const options = computed(() =>
  props.months.map((m) => ({ value: m.referenceMonth, label: `${formatMonth(m.referenceMonth)} (${statusLabels[m.status].toLowerCase()})` })),
)
</script>

<template>
  <Select
    :model-value="modelValue"
    :options="options"
    option-label="label"
    option-value="value"
    aria-label="Mês"
    class="month-switcher"
    @update:model-value="(value: string) => emit('update:modelValue', value)"
  />
</template>

<style scoped>
.month-switcher {
  min-width: 15rem;
}

@media (max-width: 640px) {
  .month-switcher {
    min-width: 0;
    width: 100%;
  }
}
</style>
