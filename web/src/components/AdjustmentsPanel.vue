<script setup lang="ts">
import { computed, reactive } from 'vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import { useNotifications } from '../stores/notifications'
import type { AdjustmentType, BillingPeriod } from '../types/api'
import { adjustmentLabels, formatCurrency, parseAmount } from '../utils/format'

const props = defineProps<{ period: BillingPeriod }>()
const emit = defineEmits<{ updated: [period: BillingPeriod] }>()

const { busy, run } = useAction()
const notifications = useNotifications()
const editable = computed(() => props.period.status === 'Open')

const form = reactive({
  residentId: '',
  type: 'Fine' as AdjustmentType,
  amount: '10',
  reason: '',
})

async function add() {
  const amount = parseAmount(form.amount)
  if (!form.residentId || !Number.isFinite(amount) || amount <= 0) {
    notifications.error('Escolha o morador e informe um valor maior que zero.')
    return
  }

  const updated = await run(
    () =>
      billingPeriodsApi.addAdjustment(props.period.referenceMonth, {
        residentId: form.residentId,
        type: form.type,
        amount,
        reason: form.reason.trim() || adjustmentLabels[form.type],
      }),
    `${adjustmentLabels[form.type]} registrada`,
  )

  if (updated) {
    emit('updated', updated)
    form.residentId = ''
    form.reason = ''
  }
}

async function remove(adjustmentId: string) {
  const updated = await run(() => billingPeriodsApi.removeAdjustment(props.period.referenceMonth, adjustmentId), 'Ajuste removido')
  if (updated) emit('updated', updated)
}
</script>

<template>
  <section class="card">
    <header class="card-header">
      <h2>Multas e descontos</h2>
    </header>

    <form v-if="editable" class="inline-form" @submit.prevent="add">
      <select v-model="form.residentId" required aria-label="Morador">
        <option value="" disabled>Morador…</option>
        <option v-for="o in period.occupancies" :key="o.residentId" :value="o.residentId">{{ o.residentName }}</option>
      </select>
      <select v-model="form.type" aria-label="Tipo">
        <option value="Fine">Multa</option>
        <option value="Discount">Desconto</option>
      </select>
      <input v-model="form.amount" type="text" inputmode="decimal" placeholder="Valor" required aria-label="Valor" class="amount" />
      <input v-model="form.reason" type="text" placeholder="Motivo (opcional)" aria-label="Motivo" />
      <button type="submit" class="primary" :disabled="busy">Registrar</button>
    </form>

    <p v-if="period.adjustments.length === 0" class="empty">Nenhuma multa ou desconto neste mês.</p>

    <ul v-else class="simple-list">
      <li v-for="a in period.adjustments" :key="a.id">
        <span>
          <strong>{{ a.residentName }}</strong>: {{ adjustmentLabels[a.type] }} de {{ formatCurrency(a.amount) }}
          <span class="muted">({{ a.reason }})</span>
        </span>
        <button v-if="editable" type="button" class="link danger" :disabled="busy" @click="remove(a.id)">Remover</button>
      </li>
    </ul>
  </section>
</template>
