<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Chart from 'primevue/chart'
import { axisColors, cssVar } from '../utils/chartColors'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import Tag from 'primevue/tag'
import StatusTag from '../components/StatusTag.vue'
import { historyApi } from '../api/history'
import ColumnFilter from '../components/ColumnFilter.vue'
import { useTableFilters } from '../composables/useTableFilters'
import { useAction } from '../composables/useAction'
import type { CashFlow, CashFlowKind, CashFlowMonth, CashFlowMonthDetail } from '../types/api'
import { formatCurrency, formatDate, formatMonth, shortMonth, statusLabels } from '../utils/format'

const { run } = useAction()
const cashFlow = ref<CashFlow | null>(null)
const detail = ref<CashFlowMonthDetail | null>(null)
const detailOpen = ref(false)

onMounted(async () => {
  cashFlow.value = (await run(historyApi.cashFlow)) ?? null
})

// Newest first in the table; oldest first (left to right) in the chart
const rows = computed(() => [...(cashFlow.value?.months ?? [])].reverse())
const recent = computed(() => (cashFlow.value?.months ?? []).slice(-18))

const chartData = computed(() => ({
  labels: recent.value.map((m) => shortMonth(m.referenceMonth)),
  datasets: [
    { label: 'Entradas', data: recent.value.map((m) => m.in), backgroundColor: cssVar('--paid', '#2b8a5e'), borderRadius: 2 },
    { label: 'Saídas', data: recent.value.map((m) => m.out), backgroundColor: cssVar('--owing', '#d9480f'), borderRadius: 2 },
  ],
}))

const money = (value: number | string) => formatCurrency(Number(value))
const chartOptions = {
  maintainAspectRatio: false,
  plugins: {
    legend: { position: 'bottom', labels: { boxWidth: 12, usePointStyle: true, color: axisColors().text } },
    tooltip: { callbacks: { label: (ctx: { dataset: { label?: string }; parsed: { y: number } }) => `${ctx.dataset.label}: ${money(ctx.parsed.y)}` } },
  },
  scales: { x: { grid: { display: false }, ticks: { color: axisColors().text } }, y: { ticks: { callback: money, color: axisColors().text }, grid: { color: axisColors().grid } } },
}

async function openMonth(month: CashFlowMonth) {
  const loaded = await run(() => historyApi.cashFlowMonth(month.referenceMonth))
  if (loaded) {
    detail.value = loaded
    detailOpen.value = true
  }
}

const kindLabels: Record<CashFlowKind, { label: string; severity: 'success' | 'danger' | 'info' | 'secondary' | 'warn' }> = {
  Payment: { label: 'Entrada', severity: 'success' },
  Refund: { label: 'Reembolso', severity: 'info' },
  Bill: { label: 'Saída', severity: 'danger' },
  PersonalAccount: { label: 'Conta pessoal', severity: 'secondary' },
  Advance: { label: 'Adiantamento', severity: 'info' },
  ToPay: { label: 'A pagar', severity: 'warn' },
}

const counted = (kind: CashFlowKind) => kind === 'Payment' || kind === 'Refund' || kind === 'Bill'
const advanceHint = 'Pago por um morador e descontado do aluguel dele: conta como entrada e como saída, sem mudar o resultado.'

const monthFilters = useTableFilters('_month', '_status', '_in', '_out', '_net', '_toPay', '_balance')
const monthRows = computed(() =>
  rows.value.map((m) => ({
    ...m,
    _month: formatMonth(m.referenceMonth),
    _status: statusLabels[m.status],
    _in: formatCurrency(m.in),
    _out: formatCurrency(m.out),
    _net: m.detailed ? formatCurrency(m.net) : 'sem despesas na planilha',
    _toPay: m.toPay ? formatCurrency(m.toPay) : '',
    _balance: formatCurrency(m.balance),
  })),
)

const lineFilters = useTableFilters('_date', 'who', 'what', '_kind', '_amount')
const lineRows = computed(() =>
  (detail.value?.lines ?? []).map((l) => ({
    ...l,
    _date: formatDate(l.date),
    _kind: kindLabels[l.kind].label,
    _amount: formatCurrency(l.amount),
  })),
)

const hasUndetailed = computed(() => (cashFlow.value?.months ?? []).some((m) => !m.detailed))

</script>

<template>
  <header class="page-header">
    <div>
      <h1>Fluxo de caixa</h1>
      <p>
        O que entrou e saiu em cada mês, como na aba "Contas do Mês". Entram os aluguéis pagos; saem as contas e os
        reembolsos. Quando um morador paga uma conta da rep do bolso, o valor é um adiantamento do aluguel: entra e sai
        ao mesmo tempo.
      </p>
    </div>
  </header>

  <template v-if="cashFlow && cashFlow.months.length">
    <section class="panel balance">
      <div>
        <span class="muted">Saldo acumulado</span>
        <strong class="big money" :class="cashFlow.balance >= 0 ? 'is-paid' : 'is-owing'">{{ formatCurrency(cashFlow.balance) }}</strong>
      </div>
      <p class="muted">
        Entradas menos saídas de todos os meses. Como cada um paga a sua parte das contas mais a caixinha, o saldo é
        basicamente a caixinha acumulada (mais multas). Transferências para a sua conta pessoal não entram, então ele não
        precisa bater com o saldo do banco.
        <template v-if="hasUndetailed">Meses importados sem as despesas ficam fora da soma.</template>
      </p>
    </section>

    <section class="panel">
      <div class="panel-header"><h2>Entradas e saídas</h2></div>
      <div class="chart"><Chart type="bar" :data="chartData" :options="chartOptions" /></div>
    </section>

    <section class="panel">
      <div class="panel-header">
        <div>
          <h2>Mês a mês</h2>
          <p>Clique num mês para ver cada lançamento.</p>
        </div>
      </div>
      <DataTable :value="monthRows" data-key="referenceMonth" size="small" row-hover class="clickable" v-model:filters="monthFilters" filter-display="row" @row-click="(e) => openMonth(e.data as CashFlowMonth)">
        <Column header="Mês" filter-field="_month" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }"><strong>{{ formatMonth(data.referenceMonth) }}</strong></template>
        </Column>
        <Column header="Situação" filter-field="_status" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }"><StatusTag :status="data.status" /></template>
        </Column>
        <Column header="Entradas" class="col-money" filter-field="_in" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <span class="is-paid">{{ formatCurrency(data.in) }}</span>
            <small v-if="data.advances" v-tooltip.top="advanceHint" class="advance-note">{{ formatCurrency(data.advances) }} em adiantamentos</small>
          </template>
        </Column>
        <Column header="Saídas" class="col-money" filter-field="_out" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }"><span class="is-owing">{{ data.out ? `− ${formatCurrency(data.out)}` : formatCurrency(0) }}</span></template>
        </Column>
        <Column header="Resultado" class="col-money" filter-field="_net" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <strong v-if="data.detailed" :class="data.net >= 0 ? 'is-paid' : 'is-owing'">{{ formatCurrency(data.net) }}</strong>
            <span v-else v-tooltip.top="'A planilha só guardou quanto cada um pagou neste mês, sem as despesas. Fica fora do saldo.'" class="muted">sem despesas</span>
          </template>
        </Column>
        <Column header="A pagar" class="col-money" filter-field="_toPay" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }"><span :class="data.toPay ? 'is-owing' : 'muted'">{{ data.toPay ? formatCurrency(data.toPay) : '—' }}</span></template>
        </Column>
        <Column header="Saldo" class="col-money" filter-field="_balance" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatCurrency(data.balance) }}</template>
        </Column>
      </DataTable>
    </section>
  </template>

  <section v-else-if="cashFlow" class="panel empty">
    <h2>Nada por aqui ainda</h2>
    <p>O fluxo de caixa aparece quando há pagamentos e contas pagas, ou depois de importar a planilha antiga em Configurações.</p>
  </section>

  <Dialog v-model:visible="detailOpen" modal :header="detail ? formatMonth(detail.summary.referenceMonth) : ''" :style="{ width: 'min(52rem, 95vw)' }">
    <template v-if="detail">
      <dl class="totals first">
        <div><dt>Entradas</dt><dd class="is-paid">{{ formatCurrency(detail.summary.in) }}</dd></div>
        <div><dt>Saídas</dt><dd class="is-owing">{{ formatCurrency(detail.summary.out) }}</dd></div>
        <div><dt>Resultado</dt><dd>{{ formatCurrency(detail.summary.net) }}</dd></div>
      </dl>
      <p v-if="detail.summary.advances" class="muted advance-text">
        Entradas e saídas incluem {{ formatCurrency(detail.summary.advances) }} em adiantamentos (contas que um morador pagou e
        foram descontadas do aluguel dele). No extrato, entra e sai {{ formatCurrency(detail.summary.advances) }} a menos.
      </p>
      <DataTable :value="lineRows" size="small" scrollable scroll-height="55vh" v-model:filters="lineFilters" filter-display="row">
        <Column header="Data" filter-field="_date" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatDate(data.date) }}</template>
        </Column>
        <Column field="who" header="Quem" filter-field="who" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column field="what" header="O quê" filter-field="what" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column header="Tipo" filter-field="_kind" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <Tag :value="kindLabels[data.kind as CashFlowKind].label" :severity="kindLabels[data.kind as CashFlowKind].severity" />
          </template>
        </Column>
        <Column header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <span v-if="data.kind === 'Advance'" v-tooltip.top="advanceHint" class="is-refund">± {{ formatCurrency(data.amount) }}</span>
            <span v-else :class="counted(data.kind) ? (data.amount >= 0 ? 'is-paid' : 'is-owing') : 'muted'">{{ formatCurrency(data.amount) }}</span>
          </template>
        </Column>
      </DataTable>
    </template>
  </Dialog>
</template>

<style scoped>
.balance {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 1rem 2.5rem;
}

.balance > div {
  display: flex;
  flex-direction: column;
}

.balance p {
  max-width: 60ch;
  font-size: 0.93rem;
}

.big {
  font-family: var(--font-display);
  font-size: 2rem;
  font-weight: 650;
}

.chart {
  height: 300px;
}

.advance-note {
  display: block;
  color: var(--ink-soft);
  font-size: 0.78rem;
  font-weight: normal;
}

.advance-text {
  margin-bottom: 1rem;
  font-size: 0.9rem;
}

.clickable :deep(tbody tr) {
  cursor: pointer;
}

.totals.first {
  margin: 0 0 1rem;
  padding-top: 0;
  border-top: 0;
}
</style>
