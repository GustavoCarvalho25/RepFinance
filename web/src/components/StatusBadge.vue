<script setup lang="ts">
import type { BillingPeriodStatus } from '../types/api'
import { statusLabels } from '../utils/format'

defineProps<{ status: BillingPeriodStatus }>()
</script>

<template>
  <span class="badge" :class="`badge-${status.toLowerCase()}`">{{ statusLabels[status] }}</span>
</template>
