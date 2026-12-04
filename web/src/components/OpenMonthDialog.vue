<script setup lang="ts">
import { ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import DatePicker from 'primevue/datepicker'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import type { BillingPeriod } from '../types/api'
import { formatMonth } from '../utils/format'

const props = defineProps<{ suggestedMonth: string }>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ opened: [period: BillingPeriod] }>()

const { busy, run } = useAction()
const selected = ref<Date>(toDate(props.suggestedMonth))

watch(visible, (isVisible) => {
  if (isVisible) selected.value = toDate(props.suggestedMonth)
})

function toDate(month: string): Date {
  const [year, monthNumber] = month.split('-').map(Number)
  return new Date(year ?? 2026, (monthNumber ?? 1) - 1, 1)
}

function toMonth(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}`
}

async function open() {
  const month = toMonth(selected.value)
  const period = await run(() => billingPeriodsApi.open(month), `${formatMonth(month)} aberto`)
  if (period) {
    visible.value = false
    emit('opened', period)
  }
}
</script>

<template>
  <Dialog v-model:visible="visible" modal header="Abrir mês" :style="{ width: '28rem' }">
    <div class="form-grid">
      <p class="muted">
        Use o mês em que as despesas aconteceram: em dezembro você fecha novembro. Moradores, quartos, regras e contas
        fixas vêm do mês anterior.
      </p>
      <div class="field">
        <label for="open-month">Mês das despesas</label>
        <DatePicker v-model="selected" input-id="open-month" view="month" date-format="mm/yy" />
      </div>
    </div>
    <template #footer>
      <Button label="Cancelar" text @click="visible = false" />
      <Button :label="`Abrir ${formatMonth(toMonth(selected))}`" :loading="busy" @click="open" />
    </template>
  </Dialog>
</template>
