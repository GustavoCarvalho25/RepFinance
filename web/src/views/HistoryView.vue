<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import StatusTag from '../components/StatusTag.vue'
import { dashboardApi } from '../api/settings'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import type { BillingPeriodSummary, Dashboard } from '../types/api'
import { formatCurrency, formatDateTime, formatMonth, shortMonth } from '../utils/format'

const router = useRouter()
const { run } = useAction()
const { months, loaded, load } = useMonths()
const dashboard = ref<Dashboard | null>(null)

onMounted(() =>
  run(async () => {
    const [, data] = await Promise.all([load(), dashboardApi.get(6)])
    dashboard.value = data
  }),
)

function goTo(month: BillingPeriodSummary) {
  const name = month.status === 'Published' ? 'settlement' : 'closing'
  router.push({ name, params: { month: month.referenceMonth } })
}

/** Resident × month grid of what each one paid in the last 6 published months. */
const residentMonths = computed(() => (dashboard.value?.months ?? []).filter((m) => m.status !== 'Open').map((m) => m.referenceMonth))
const residentRows = computed(() =>
  (dashboard.value?.residents ?? []).map((r) => ({
    name: r.residentName,
    byMonth: Object.fromEntries(r.months.map((m) => [m.referenceMonth, m.amountDue])) as Record<string, number>,
  })),
)
</script>

<template>
  <header class="page-header">
    <div>
      <h1>Histórico</h1>
      <p>Todos os meses, do mais recente ao mais antigo.</p>
    </div>
  </header>

  <section class="panel">
    <DataTable :value="months" data-key="id" size="small" :loading="!loaded" row-hover @row-click="(e) => goTo(e.data as BillingPeriodSummary)">
      <template #empty>Nenhum mês registrado.</template>
      <Column header="Mês">
        <template #body="{ data }"><strong>{{ formatMonth(data.referenceMonth) }}</strong></template>
      </Column>
      <Column header="Situação">
        <template #body="{ data }"><StatusTag :status="data.status" /></template>
      </Column>
      <Column field="residentCount" header="Moradores" class="col-money" />
      <Column header="Total das contas" class="col-money">
        <template #body="{ data }">{{ formatCurrency(data.totalExpenses) }}</template>
      </Column>
      <Column header="Publicado em">
        <template #body="{ data }">{{ formatDateTime(data.publishedAt) }}</template>
      </Column>
      <Column header-style="width: 8rem">
        <template #body="{ data }">
          <Button :label="data.status === 'Published' ? 'Conferir' : 'Abrir'" size="small" text @click.stop="goTo(data)" />
        </template>
      </Column>
    </DataTable>
  </section>

  <section v-if="residentMonths.length" class="panel">
    <div class="panel-header">
      <div>
        <h2>Quanto cada um pagou</h2>
        <p>Últimos meses publicados. Valor negativo é reembolso da rep.</p>
      </div>
    </div>
    <DataTable :value="residentRows" data-key="name" size="small" scrollable>
      <Column field="name" header="Morador" frozen />
      <Column v-for="month in residentMonths" :key="month" :header="shortMonth(month)" class="col-money">
        <template #body="{ data }">
          <span v-if="data.byMonth[month] === undefined" class="muted">—</span>
          <span v-else :class="data.byMonth[month] < 0 ? 'is-refund' : ''">{{ formatCurrency(data.byMonth[month]) }}</span>
        </template>
      </Column>
    </DataTable>
  </section>
</template>
