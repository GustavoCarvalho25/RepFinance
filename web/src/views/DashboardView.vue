<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import Chart from 'primevue/chart'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import CycleHero from '../components/CycleHero.vue'
import OpenMonthDialog from '../components/OpenMonthDialog.vue'
import ColumnFilter from '../components/ColumnFilter.vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import { dashboardApi } from '../api/settings'
import { settlementApi } from '../api/settlement'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import { useTableFilters } from '../composables/useTableFilters'
import type { BillingPeriod, Dashboard, ExpenseCategory, Settlement } from '../types/api'
import { categoryLabels, formatCurrency, formatMonth, shortMonth } from '../utils/format'
import { axisColors, colorOf, primaryShade, withAlpha } from '../utils/chartColors'
import {
  amountOf,
  byYear,
  categoryRanking,
  change,
  expensesOf,
  formatChange,
  pickPeriod,
  sum,
  type PeriodChoice,
  type PeriodKind,
} from '../utils/analytics'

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
      dashboardApi.get(0), // the whole history: every filter below runs here, without going back to the server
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

// ---------- filters: period and category (remembered in this browser) ----------

/** Only months with calculated values (published or closed) are analysed. */
const history = computed(() => dashboard.value?.months.filter((m) => m.status !== 'Open') ?? [])

const storageKey = 'repfinance.dashboard'
function remembered(): { choice: PeriodChoice; category: ExpenseCategory | null } {
  try {
    const saved = JSON.parse(localStorage.getItem(storageKey) ?? 'null')
    if (saved?.choice?.kind) return saved
  } catch {
    /* storage unavailable: defaults */
  }
  return { choice: { kind: '12m' }, category: null }
}

const initial = remembered()
const periodKind = ref<PeriodKind>(initial.choice.kind)
const customFrom = ref<string | undefined>(initial.choice.from)
const customTo = ref<string | undefined>(initial.choice.to)
const category = ref<ExpenseCategory | null>(initial.category)

watch([periodKind, customFrom, customTo, category], () => {
  try {
    localStorage.setItem(
      storageKey,
      JSON.stringify({ choice: { kind: periodKind.value, from: customFrom.value, to: customTo.value }, category: category.value }),
    )
  } catch {
    /* not remembered, no harm */
  }
})

const periodOptions: { label: string; value: PeriodKind }[] = [
  { label: '6 meses', value: '6m' },
  { label: '12 meses', value: '12m' },
  { label: 'Este ano', value: 'year' },
  { label: 'Tudo', value: 'all' },
  { label: 'Escolher', value: 'custom' },
]

const monthOptions = computed(() =>
  [...history.value].reverse().map((m) => ({ label: formatMonth(m.referenceMonth), value: m.referenceMonth })),
)

const period = computed(() => pickPeriod(history.value, { kind: periodKind.value, from: customFrom.value, to: customTo.value }))
const periodMonths = computed(() => period.value.months)
const monthCount = computed(() => periodMonths.value.length)
const rangeText = computed(() => {
  const list = periodMonths.value
  if (!list.length) return 'nenhum mês'
  const first = list[0]!.referenceMonth
  const last = list[list.length - 1]!.referenceMonth
  return first === last ? formatMonth(first) : `${formatMonth(first)} a ${formatMonth(last)}`
})

function pickCategory(value: ExpenseCategory) {
  category.value = category.value === value ? null : value
}

const categoryName = computed(() => (category.value ? categoryLabels[category.value] : ''))

// ---------- numbers of the period ----------

const totalOf = (list: typeof periodMonths.value) => sum(list.map((m) => amountOf(m, category.value)))
const total = computed(() => totalOf(periodMonths.value))
const previousTotal = computed(() => (period.value.previous.length ? totalOf(period.value.previous) : null))
const totalChange = computed(() => change(total.value, previousTotal.value))

const perMonth = computed(() => (monthCount.value ? total.value / monthCount.value : 0))

const peak = computed(() => {
  let best: { month: string; amount: number } | null = null
  for (const m of periodMonths.value) {
    const amount = amountOf(m, category.value)
    if (!best || amount > best.amount) best = { month: m.referenceMonth, amount }
  }
  return best
})

/** What each resident paid for it, per month lived: total ÷ (residents × months). */
const residentMonths = computed(() => sum(periodMonths.value.map((m) => m.residentCount)))
const perResident = computed(() => (residentMonths.value ? total.value / residentMonths.value : 0))
const previousPerResident = computed(() => {
  const count = sum(period.value.previous.map((m) => m.residentCount))
  return count && previousTotal.value !== null ? previousTotal.value / count : null
})
const perResidentChange = computed(() => change(perResident.value, previousPerResident.value))

const allExpenses = computed(() => sum(periodMonths.value.map((m) => m.totalExpenses)))
const shareOfAll = computed(() => (allExpenses.value ? total.value / allExpenses.value : 0))

/** Kitty and fines: rent view collected minus everything spent. */
const leftover = computed(() => sum(periodMonths.value.map((m) => m.collected - m.totalExpenses)))

const ranking = computed(() => categoryRanking(period.value))
const biggestShare = computed(() => ranking.value[0]?.share ?? 1)

// ---------- charts ----------

const money = (value: number | string) => formatCurrency(Number(value))
const moneyTooltip = {
  callbacks: {
    label: (ctx: { dataset: { label?: string }; parsed: { y: number | null } }) =>
      ctx.parsed.y === null ? '' : `${ctx.dataset.label}: ${money(ctx.parsed.y)}`,
  },
}

const evolutionChart = computed(() => {
  const labels = periodMonths.value.map((m) => shortMonth(m.referenceMonth))

  if (category.value) {
    const color = colorOf(category.value)
    return {
      labels,
      datasets: [
        {
          type: 'line',
          label: 'Média do período',
          data: periodMonths.value.map(() => perMonth.value),
          borderColor: axisColors().ink,
          borderDash: [6, 4],
          borderWidth: 1.5,
          pointRadius: 0,
          fill: false,
        },
        {
          type: 'bar',
          label: categoryName.value,
          data: periodMonths.value.map((m) => amountOf(m, category.value)),
          backgroundColor: color,
          borderRadius: 3,
        },
      ],
    }
  }

  const present = ranking.value.map((r) => r.category)
  return {
    labels,
    datasets: present.map((c) => ({
      type: 'bar',
      label: categoryLabels[c],
      backgroundColor: colorOf(c),
      data: periodMonths.value.map((m) => amountOf(m, c)),
      borderRadius: 2,
    })),
  }
})

const evolutionOptions = computed(() => ({
  maintainAspectRatio: false,
  interaction: { mode: 'index', intersect: false },
  plugins: {
    legend: { display: !category.value, position: 'bottom', labels: { boxWidth: 12, usePointStyle: true, color: axisColors().text } },
    tooltip: moneyTooltip,
  },
  scales: {
    x: { stacked: !category.value, grid: { display: false }, ticks: { color: axisColors().text } },
    y: { stacked: !category.value, ticks: { callback: money, color: axisColors().text }, grid: { color: axisColors().grid } },
  },
}))

const residentChart = computed(() => ({
  labels: periodMonths.value.map((m) => shortMonth(m.referenceMonth)),
  datasets: [
    {
      label: category.value ? `${categoryName.value} por morador` : 'Média por morador',
      data: periodMonths.value.map((m) =>
        category.value ? (m.residentCount ? amountOf(m, category.value) / m.residentCount : 0) : m.averagePerResident,
      ),
      borderColor: primaryShade(600),
      backgroundColor: withAlpha(primaryShade(600), 0.08),
      fill: true,
      tension: 0.25,
      pointRadius: monthCount.value > 24 ? 0 : 3,
    },
  ],
}))

const monthInitials = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez']

const yearChart = computed(() => {
  const years = byYear(history.value, category.value)
  const yearShades = [primaryShade(300), primaryShade(500), primaryShade(800)] // older years lighter
  return {
    labels: monthInitials,
    datasets: years.map(([year, values], index) => ({
      label: year,
      data: values,
      borderColor: yearShades[yearShades.length - years.length + index] ?? primaryShade(600),
      backgroundColor: 'transparent',
      borderWidth: index === years.length - 1 ? 2.5 : 1.5,
      tension: 0.25,
      pointRadius: 2,
      spanGaps: false,
    })),
  }
})

const lineOptions = (legend: boolean) => ({
  maintainAspectRatio: false,
  interaction: { mode: 'index', intersect: false },
  plugins: { legend: { display: legend, position: 'bottom', labels: { boxWidth: 12, usePointStyle: true, color: axisColors().text } }, tooltip: moneyTooltip },
  scales: { x: { grid: { display: false }, ticks: { color: axisColors().text } }, y: { ticks: { callback: money, color: axisColors().text }, grid: { color: axisColors().grid } } },
})

// ---------- expenses of the period ----------

const lineFilters = useTableFilters('_month', 'description', '_category', '_payer', '_amount')
const lineRows = computed(() =>
  expensesOf(dashboard.value?.expenses ?? [], period.value, category.value).map((e, index) => ({
    ...e,
    key: `${e.referenceMonth}-${index}`,
    _month: formatMonth(e.referenceMonth),
    _category: categoryLabels[e.category],
    _payer: e.paidByResidentName ?? 'Conta da rep',
    _amount: formatCurrency(e.amount),
  })),
)
</script>

<template>
  <header class="page-header">
    <div>
      <h1>Painel</h1>
      <p>Onde a rep está no ciclo do mês e para onde vai o dinheiro.</p>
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
      <!-- Filters: everything below follows them -->
      <section class="panel filters" aria-label="Filtros da análise">
        <div class="filters-row">
          <div>
            <h2>{{ category ? categoryName : 'Gastos da rep' }}</h2>
            <p class="muted">{{ rangeText }}, {{ monthCount }} {{ monthCount === 1 ? 'mês' : 'meses' }} fechados</p>
          </div>
          <div class="filters-controls">
            <SelectButton
              v-model="periodKind"
              :options="periodOptions"
              option-label="label"
              option-value="value"
              :allow-empty="false"
              aria-label="Período"
            />
            <div v-if="periodKind === 'custom'" class="custom-range">
              <Select v-model="customFrom" :options="monthOptions" option-label="label" option-value="value" placeholder="De" aria-label="De" />
              <Select v-model="customTo" :options="monthOptions" option-label="label" option-value="value" placeholder="Até" aria-label="Até" />
            </div>
          </div>
        </div>
        <div v-if="category" class="category-filter">
          <span class="swatch" :style="{ background: colorOf(category) }" aria-hidden="true" />
          Mostrando só <strong>{{ categoryName }}</strong>
          <Button label="Ver todas as categorias" icon="pi pi-times" size="small" text @click="category = null" />
        </div>

        <dl class="kpis">
          <div>
            <dt>{{ category ? `Total de ${categoryName}` : 'Gasto no período' }}</dt>
            <dd>{{ formatCurrency(total) }}</dd>
            <small v-if="totalChange !== null" :class="totalChange > 0 ? 'is-owing' : 'is-paid'">
              {{ formatChange(totalChange) }} em relação a {{ period.comparisonLabel }}
            </small>
          </div>
          <div>
            <dt>Por mês</dt>
            <dd>{{ formatCurrency(perMonth) }}</dd>
            <small v-if="peak" class="muted">maior em {{ shortMonth(peak.month) }}: {{ formatCurrency(peak.amount) }}</small>
          </div>
          <div>
            <dt>Por morador, por mês</dt>
            <dd>{{ formatCurrency(perResident) }}</dd>
            <small v-if="perResidentChange !== null" :class="perResidentChange > 0 ? 'is-owing' : 'is-paid'">
              {{ formatChange(perResidentChange) }} em relação a {{ period.comparisonLabel }}
            </small>
          </div>
          <div v-if="category">
            <dt>Parte do gasto total</dt>
            <dd>{{ Math.round(shareOfAll * 100) }}%</dd>
            <small class="muted">de {{ formatCurrency(allExpenses) }} no período</small>
          </div>
          <div v-else>
            <dt>Sobra</dt>
            <dd :class="leftover >= 0 ? 'is-paid' : 'is-owing'">{{ formatCurrency(leftover) }}</dd>
            <small class="muted">caixinha e multas, arrecadado menos gasto</small>
          </div>
        </dl>
      </section>

      <div class="analysis">
        <section class="panel">
          <div class="panel-header">
            <div>
              <h2>Mês a mês</h2>
              <p v-if="category">A linha tracejada é a média do período.</p>
              <p v-else>Cada cor é uma categoria. Clique numa categoria ao lado para ver só ela.</p>
            </div>
          </div>
          <div class="chart-tall">
            <Chart type="bar" :data="evolutionChart" :options="evolutionOptions" />
          </div>
        </section>

        <section class="panel">
          <div class="panel-header">
            <div>
              <h2>Para onde vai o dinheiro</h2>
              <p>Clique para filtrar o painel inteiro.</p>
            </div>
          </div>
          <ul class="ranking">
            <li v-for="item in ranking" :key="item.category">
              <button
                type="button"
                class="ranking-item"
                :class="{ 'is-selected': category === item.category, 'is-dimmed': category && category !== item.category }"
                :aria-pressed="category === item.category"
                @click="pickCategory(item.category)"
              >
                <span class="ranking-top">
                  <span class="ranking-name">{{ categoryLabels[item.category] }}</span>
                  <span class="money">{{ formatCurrency(item.amount) }}</span>
                </span>
                <span class="ranking-bar" aria-hidden="true">
                  <span :style="{ width: `${(item.share / biggestShare) * 100}%`, background: colorOf(item.category) }" />
                </span>
                <span class="ranking-meta muted">
                  {{ Math.round(item.share * 100) }}% do total, {{ formatCurrency(item.perMonth) }}/mês
                  <span v-if="item.change !== null" :class="item.change > 0 ? 'is-owing' : 'is-paid'">, {{ formatChange(item.change) }}</span>
                </span>
              </button>
            </li>
          </ul>
        </section>
      </div>

      <div class="grid-2">
        <section class="panel">
          <div class="panel-header">
            <div>
              <h2>{{ category ? `${categoryName} por morador` : 'Média por morador' }}</h2>
              <p>{{ category ? 'Quanto cada morador pagou por isso no mês.' : 'Valor médio que cada um pagou no mês.' }}</p>
            </div>
          </div>
          <div class="chart">
            <Chart type="line" :data="residentChart" :options="lineOptions(false)" />
          </div>
        </section>

        <section class="panel">
          <div class="panel-header">
            <div>
              <h2>Ano contra ano</h2>
              <p>Os mesmos meses em anos diferentes, para ver a época do ano (luz no inverno, água no verão).</p>
            </div>
          </div>
          <div class="chart">
            <Chart type="line" :data="yearChart" :options="lineOptions(true)" />
          </div>
        </section>
      </div>

      <section class="panel">
        <div class="panel-header">
          <div>
            <h2>Lançamentos</h2>
            <p>
              {{ lineRows.length }} lançamento(s){{ category ? ` de ${categoryName}` : '' }} no período. Meses importados da
              planilha têm uma linha por categoria.
            </p>
          </div>
        </div>
        <DataTable
          :value="lineRows"
          data-key="key"
          size="small"
          paginator
          :rows="10"
          v-model:filters="lineFilters"
          filter-display="row"
        >
          <template #empty>Nada neste período.</template>
          <Column field="description" header="Descrição" filter-field="description" :show-filter-menu="false">
            <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          </Column>
          <Column header="Mês" filter-field="_month" :show-filter-menu="false">
            <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ data._month }}</template>
          </Column>
          <Column header="Categoria" filter-field="_category" :show-filter-menu="false">
            <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">
              <span class="swatch" :style="{ background: colorOf(data.category as ExpenseCategory) }" aria-hidden="true" />
              {{ data._category }}
            </template>
          </Column>
          <Column header="Quem pagou" filter-field="_payer" :show-filter-menu="false">
            <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ data._payer }}</template>
          </Column>
          <Column header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
            <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ data._amount }}</template>
          </Column>
        </DataTable>
      </section>
    </template>

    <section v-else class="panel empty">
      <h2>Os gráficos aparecem depois do primeiro mês publicado</h2>
      <p>Feche as contas de um mês e publique para começar o histórico.</p>
    </section>
  </template>

  <OpenMonthDialog v-model:visible="openDialog" :suggested-month="nextToOpen" @opened="onOpened" />
</template>

<style scoped>
.filters {
  margin-bottom: 1.25rem;
}

.filters-row {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
}

.filters-row p {
  margin-top: 0.25rem;
  font-size: 0.93rem;
}

.filters-controls {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 0.5rem;
}

.custom-range {
  display: flex;
  gap: 0.5rem;
}

.category-filter {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.35rem;
  margin-top: 0.75rem;
  padding: 0.35rem 0.5rem 0.35rem 0.75rem;
  border-radius: var(--radius-control);
  background: var(--brand-soft);
  width: fit-content;
}

/* The key numbers: one strip, separated by hairlines, the value in the display face */
.kpis {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  margin: 1.25rem 0 0;
  border-top: 1px solid var(--line);
}

.kpis > div {
  padding: 1rem 1.25rem 0.25rem;
  border-left: 1px solid var(--line);
}

.kpis > div:first-child {
  padding-left: 0;
  border-left: 0;
}

.kpis dt {
  font-size: 0.85rem;
  color: var(--ink-soft);
}

.kpis dd {
  margin: 0.15rem 0 0.2rem;
  font-family: var(--font-display);
  font-size: 1.6rem;
  font-weight: 650;
  letter-spacing: -0.02em;
  font-variant-numeric: tabular-nums;
}

.kpis small {
  display: block;
  font-size: 0.82rem;
  line-height: 1.35;
}

.analysis {
  display: grid;
  grid-template-columns: minmax(0, 1.7fr) minmax(0, 1fr);
  gap: 1.25rem;
  margin-bottom: 1.25rem;
}

.analysis > .panel + .panel {
  margin-top: 0;
}

.grid-2 {
  margin-bottom: 1.25rem;
}

.chart-tall {
  height: 340px;
}

.chart {
  height: 260px;
}

/* Ranking: a bar in the category colour, scaled to the biggest one */
.ranking {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0.15rem;
  max-height: 360px;
  overflow-y: auto;
}

.ranking-item {
  display: flex;
  flex-direction: column;
  gap: 0.3rem;
  width: 100%;
  padding: 0.55rem 0.6rem;
  border: 0;
  border-radius: var(--radius-control);
  background: none;
  font: inherit;
  color: inherit;
  text-align: left;
  cursor: pointer;
}

.ranking-item:hover {
  background: var(--paper);
}

.ranking-item.is-selected {
  background: var(--brand-soft);
  box-shadow: inset 3px 0 0 var(--brand);
}

.ranking-item.is-dimmed {
  opacity: 0.55;
}

.ranking-top {
  display: flex;
  justify-content: space-between;
  gap: 0.75rem;
  font-weight: 600;
}

.ranking-bar {
  display: block;
  height: 6px;
  border-radius: 3px;
  background: var(--paper);
  overflow: hidden;
}

.ranking-bar > span {
  display: block;
  height: 100%;
  border-radius: 3px;
}

.ranking-meta {
  font-size: 0.82rem;
}

.swatch {
  display: inline-block;
  width: 0.7rem;
  height: 0.7rem;
  border-radius: 3px;
  margin-right: 0.4rem;
  vertical-align: baseline;
}

@media (max-width: 1100px) {
  .analysis {
    grid-template-columns: minmax(0, 1fr);
  }

  .ranking {
    max-height: none;
  }
}

@media (max-width: 900px) {
  .kpis {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .kpis > div:nth-child(3) {
    padding-left: 0;
    border-left: 0;
  }

  .filters-controls {
    align-items: stretch;
    width: 100%;
  }
}

@media (max-width: 640px) {
  .kpis dd {
    font-size: 1.25rem;
  }

  .kpis > div {
    padding: 0.75rem 0.75rem 0.25rem;
  }

  .filters-controls :deep(.p-selectbutton) {
    display: flex;
    overflow-x: auto;
  }

  .custom-range > * {
    flex: 1;
    min-width: 0;
  }

  .chart-tall {
    height: 300px;
  }
}
</style>
