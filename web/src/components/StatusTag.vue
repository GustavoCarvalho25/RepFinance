<script setup lang="ts">
import { computed } from 'vue'
import Tag from 'primevue/tag'
import type { BillingPeriodStatus } from '../types/api'
import { statusHints, statusLabels } from '../utils/format'

const props = defineProps<{ status: BillingPeriodStatus; hint?: boolean }>()

const severity = computed(() =>
  props.status === 'Open' ? 'warn' : props.status === 'Published' ? 'info' : 'success',
)
</script>

<template>
  <Tag :severity="severity" :value="hint ? statusHints[status] : statusLabels[status]" />
</template>
