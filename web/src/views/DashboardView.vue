<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import Chart from 'primevue/chart'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import CycleHero from '../components/CycleHero.vue'
import OpenMonthDialog from '../components/OpenMonthDialog.vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import { dashboardApi } from '../api/settings'
import { settlementApi } from '../api/settlement'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import type { BillingPeriod, Dashboard, ExpenseCategory, Settlement } from '../types/api'
import { categoryLabels, formatCurrency, formatMonth, shortMonth } from '../utils/format'
import { categoryColors } from '../utils/chartColors'

const router = useRouter()
const { run } = useAction()
const { months, loaded, load: loadMonths, latest, nextToOpen } = useMonths()

const dashboard = ref<Dashboard | null>(null)
const awaiting = ref<Settlement | null>(null)
const gathering = ref<BillingPeriod | null>(null)
const openDialog = ref(false)

onMounted(load)

async function load() {
  await run(async () => {
    await loadMonths()
    const published = latest('Published')
    const open = latest('Open')
    const [data, settlement, period] = await Promise.all([
      dashboardApi.get(12),
      published ? settlementApi.get(published.referenceMonth) : Promise.resolve(null),
      open ? billingPeriodsApi.get(open.referenceMonth) : Promise.resolve(null),
    ])
    dashboard.value = data
    awaiting.value = settlement
    gathering.value = period
  })
}

function onOpened(period: BillingPeriod) {
  router.push({ name: 'closing', params: { month: period.referenceMonth } })
}

// Only months with calculated values (published or closed) go into the charts
const history = computed(() => dashboard.value?.months.filter((m) => m.status !== 'Open') ?? [])
const latestClosed = computed(() => history.value[history.value.length - 1])
const previousClosed = computed(() => history.value[history.value.length - 2])

const categories = computed(() => {
  const present = new Set(history.value.flatMap((m) => m.byCategory.map((c) => c.category)))
  return (Object.keys(categoryLabels) as ExpenseCategory[]).filter((c) => present.has(c))
})

const totalsChart = computed(() => ({
  labels: history.value.map((m) => shortMonth(m.referenceMonth)),
  datasets: categories.value.map((category) => ({
    label: categoryLabels[category],
    backgroundColor: categoryColors[category],
    data: history.value.map((m) => m.byCategory.find((c) => c.category === category)?.amount ?? 0),
    borderRadius: 2,
  })),
}))

const averageChart = computed(() => ({
  labels: history.value.map((m) => shortMonth(m.referenceMonth)),
  datasets: [
    {
      label: 'Média por morador',
      data: history.value.map((m) => m.averagePerResident),
      borderColor: '#5b2a86',
      backgroundColor: 'rgba(91, 42, 134, 0.08)',
      fill: true,
      tension: 0.25,
      pointRadius: 3,
    },
  ],
}))

const money = (value: number | string) => formatCurrency(Number(value))

const stackedOptions = {
  maintainAspectRatio: false,
  plugins: {
    legend: { position: 'bottom', labels: { boxWidth: 12, usePointStyle: true } },
    tooltip: { callbacks: { label: (ctx: { dataset: { label?: string }; parsed: { y: number } }) => `${ctx.dataset.label}: ${money(ctx.parsed.y)}` } },
  },
  scales: {
    x: { stacked: true, grid: { display: false } },
    y: { stacked: true, ticks: { callback: money }, grid: { color: '#eef0f6' } },
  },
}

const lineOptions = {
  maintainAspectRatio: false,
  plugins: {
    legend: { display: false },
    tooltip: { callbacks: { label: (ctx: { parsed: { y: number } }) => money(ctx.parsed.y) } },
  },
  scales: {
    x: { grid: { display: false } },
    y: { ticks: { callback: money }, grid: { color: '#eef0f6' } },
  },
}

/** Latest month by category, with the change from the month before (honest comparison: same category, previous month). */
const breakdown = computed(() => {
  const current = latestClosed.value
  if (!current) return []
  return [...current.byCategory]
    .sort((a, b) => b.amount - a.amount)
    .map((c) => {
      const before = previousClosed.value?.byCategory.find((p) => p.category === c.category)?.amount
      return {
        category: c.category,
        label: categoryLabels[c.category],
        amount: c.amount,
        share: current.totalExpenses ? c.amount / current.totalExpenses : 0,
        change: before === undefined ? null : c.amount - before,
      }
    })
})
</script>

<template>
  <header class="page-header">
    <div>
      <h1>Painel</h1>
      <p>Onde a rep está no ciclo do mês e como as contas vêm mudando.</p>
    </div>
  </header>

  <section v-if="loaded && months.length === 0" class="panel empty">
    <h2>Vamos começar</h2>
    <p>Cadastre moradores, quartos e contas fixas. Depois abra o primeiro mês para lançar as despesas.</p>
    <div class="actions" style="justify-content: center">
      <Button label="Ir para Configurações" severity="secondary" @click="router.push({ name: 'settings' })" />
      <Button label="Abrir mês" icon="pi pi-plus" @click="openDialog = true" />
    </div>
  </section>

  <template v-else-if="loaded">
    <CycleHero :awaiting="awaiting" :gathering="gathering" :next-to-open="nextToOpen" @open="openDialog = true" />

    <template v-if="history.length">
      <section class="panel">
        <div class="panel-header">
          <div>
            <h2>Contas por mês</h2>
            <p>Total de cada mês publicado, separado por categoria.</p>
          </div>
        </div>
        <div class="chart-tall">
          <Chart type="bar" :data="totalsChart" :options="stackedOptions" />
        </div>
      </section>

      <div class="grid-2">
        <section class="panel">
          <div class="panel-header">
            <div>
              <h2>Média por morador</h2>
              <p>Valor médio que cada um pagou no mês.</p>
            </div>
          </div>
          <div class="chart">
            <Chart type="line" :data="averageChart" :options="lineOptions" />
          </div>
        </section>

        <section v-if="latestClosed" class="panel">
          <div class="panel-header">
            <div>
              <h2>{{ formatMonth(latestClosed.referenceMonth) }} por categoria</h2>
              <p v-if="previousClosed">Diferença em relação a {{ formatMonth(previousClosed.referenceMonth) }}.</p>
            </div>
          </div>
          <DataTable :value="breakdown" data-key="category" size="small">
            <Column header="Categoria">
              <template #body="{ data }">
                <span class="swatch" :style="{ background: categoryColors[data.category as ExpenseCategory] }" aria-hidden="true" />
                {{ data.label }}
              </template>
            </Column>
            <Column header="Valor" class="col-money">
              <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
            </Column>
            <Column header="Parte" class="col-money">
              <template #body="{ data }">{{ Math.round(data.share * 100) }}%</template>
            </Column>
            <Column v-if="previousClosed" header="Mudou" class="col-money">
              <template #body="{ data }">
                <span v-if="data.change === null" class="muted">novo</span>
                <span v-else-if="data.change === 0" class="muted">igual</span>
                <span v-else :class="data.change > 0 ? 'is-owing' : 'is-paid'">
                  {{ data.change > 0 ? '+' : '−' }} {{ formatCurrency(Math.abs(data.change)) }}
                </span>
              </template>
            </Column>
          </DataTable>
        </section>
      </div>
    </template>

    <section v-else class="panel empty">
      <h2>Os gráficos aparecem depois do primeiro mês publicado</h2>
      <p>Feche as contas de um mês e publique para começar o histórico.</p>
    </section>
  </template>

  <OpenMonthDialog v-model:visible="openDialog" :suggested-month="nextToOpen" @opened="onOpened" />
</template>

<style scoped>
.chart-tall {
  height: 320px;
}

.chart {
  height: 260px;
}

.swatch {
  display: inline-block;
  width: 0.7rem;
  height: 0.7rem;
  border-radius: 3px;
  margin-right: 0.4rem;
  vertical-align: baseline;
}
</style>
