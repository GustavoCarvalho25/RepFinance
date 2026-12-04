<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { billingPeriodsApi } from '../api/billingPeriods'
import StatusBadge from '../components/StatusBadge.vue'
import { useAction } from '../composables/useAction'
import type { BillingPeriodSummary } from '../types/api'
import { currentMonth, formatCurrency, formatDateTime, formatMonth, nextMonth } from '../utils/format'

const router = useRouter()
const { busy, run } = useAction()

const periods = ref<BillingPeriodSummary[]>([])
const loaded = ref(false)
const newMonth = ref('')
const copyPrevious = ref(true)

// The list comes most recent first, so the suggestion is the month after the first item.
const suggestedMonth = computed(() => {
  const latest = periods.value[0]
  return latest ? nextMonth(latest.referenceMonth) : currentMonth()
})

async function load() {
  const result = await run(() => billingPeriodsApi.list())
  if (result) {
    periods.value = result
    newMonth.value = suggestedMonth.value
  }
  loaded.value = true
}

async function open() {
  if (!newMonth.value) return
  const period = await run(
    () => billingPeriodsApi.open(newMonth.value, copyPrevious.value),
    `${formatMonth(newMonth.value)} aberto`,
  )
  if (period) await router.push({ name: 'billing-period', params: { month: period.referenceMonth } })
}

onMounted(load)
</script>

<template>
  <h1>Competências</h1>

  <section class="card">
    <header class="card-header">
      <h2>Abrir novo mês</h2>
    </header>
    <form class="inline-form" @submit.prevent="open">
      <input v-model="newMonth" type="month" required aria-label="Mês" />
      <label class="checkbox">
        <input v-model="copyPrevious" type="checkbox" />
        Trazer moradores e quartos do mês anterior
      </label>
      <button type="submit" class="primary" :disabled="busy">Abrir mês</button>
    </form>
  </section>

  <section class="card">
    <p v-if="loaded && periods.length === 0" class="empty">Nenhum mês aberto ainda. Comece abrindo o primeiro acima.</p>

    <div v-else class="table-wrapper">
      <table>
        <thead>
          <tr>
            <th>Mês</th>
            <th>Situação</th>
            <th class="number">Moradores</th>
            <th class="number">Total das contas</th>
            <th>Publicado em</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="p in periods" :key="p.id">
            <td>
              <RouterLink :to="{ name: 'billing-period', params: { month: p.referenceMonth } }">
                {{ formatMonth(p.referenceMonth) }}
              </RouterLink>
            </td>
            <td><StatusBadge :status="p.status" /></td>
            <td class="number">{{ p.residentCount }}</td>
            <td class="number">{{ formatCurrency(p.totalExpenses) }}</td>
            <td class="muted">{{ formatDateTime(p.publishedAt) }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
