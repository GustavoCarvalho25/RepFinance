<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Tabs from 'primevue/tabs'
import TabList from 'primevue/tablist'
import Tab from 'primevue/tab'
import TabPanels from 'primevue/tabpanels'
import TabPanel from 'primevue/tabpanel'
import Tag from 'primevue/tag'
import StatusTag from '../components/StatusTag.vue'
import ResidentTimeline from '../components/ResidentTimeline.vue'
import ExportSpreadsheetDialog from '../components/ExportSpreadsheetDialog.vue'
import { dashboardApi } from '../api/settings'
import { historyApi } from '../api/history'
import ColumnFilter from '../components/ColumnFilter.vue'
import { useTableFilters } from '../composables/useTableFilters'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import type { BillingPeriodSummary, Dashboard, ResidentStay } from '../types/api'
import { formatCurrency, formatDateTime, formatMonth, shortMonth, statusLabels } from '../utils/format'

const router = useRouter()
const { run } = useAction()
const { months, loaded, load } = useMonths()
const dashboard = ref<Dashboard | null>(null)
const stays = ref<ResidentStay[]>([])
const expanded = ref<Record<string, boolean>>({})
const exportDialog = ref(false)

onMounted(() =>
  run(async () => {
    const [, data, residentStays] = await Promise.all([load(), dashboardApi.get(6), historyApi.residentStays()])
    dashboard.value = data
    stays.value = residentStays
  }),
)

/** "Julho/2021 a Setembro/2026" plus how long that is */
function stayLength(stay: ResidentStay) {
  const years = Math.floor(stay.monthCount / 12)
  const months = stay.monthCount % 12
  const parts = [years ? `${years} ano${years > 1 ? 's' : ''}` : '', months ? `${months} ${months > 1 ? 'meses' : 'mês'}` : '']
  return parts.filter(Boolean).join(' e ')
}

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

// Text the cells show, so the column filters match what the person reads
const monthFilters = useTableFilters('_month', '_status', '_residents', '_total', '_published')
const monthRows = computed(() =>
  months.value.map((m) => ({
    ...m,
    _month: formatMonth(m.referenceMonth),
    _status: statusLabels[m.status],
    _residents: String(m.residentCount),
    _total: formatCurrency(m.totalExpenses),
    _published: formatDateTime(m.publishedAt),
  })),
)

const stayFilters = useTableFilters('name', '_status', '_period', '_time', '_paid')
const stayRows = computed(() =>
  stays.value.map((s) => ({
    ...s,
    _status: s.isActive ? 'Mora na rep' : 'Saiu',
    _period: `${formatMonth(s.firstMonth)} a ${formatMonth(s.lastMonth)}`,
    _time: stayLength(s),
    _paid: formatCurrency(s.totalPaid),
  })),
)

const gridFilters = useTableFilters('name')

</script>

<template>
  <header class="page-header">
    <div>
      <h1>Histórico</h1>
      <p>Todos os meses e o tempo de cada morador na rep.</p>
    </div>
    <div class="actions">
      <Button label="Exportar para a planilha" icon="pi pi-file-excel" severity="secondary" @click="exportDialog = true" />
    </div>
  </header>
  <ExportSpreadsheetDialog v-model:visible="exportDialog" />

  <Tabs value="months" class="panel tabs-panel">
    <TabList>
      <Tab value="months">Meses</Tab>
      <Tab value="timeline">Linha do tempo</Tab>
      <Tab value="residents">Moradores</Tab>
    </TabList>
    <TabPanels>
      <TabPanel value="months">
        <DataTable :value="monthRows" data-key="id" size="small" :loading="!loaded" row-hover v-model:filters="monthFilters" filter-display="row" @row-click="(e) => goTo(e.data as BillingPeriodSummary)">
          <template #empty>Nenhum mês registrado.</template>
          <Column header="Mês" filter-field="_month" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }"><strong>{{ formatMonth(data.referenceMonth) }}</strong></template>
          </Column>
          <Column header="Situação" filter-field="_status" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }"><StatusTag :status="data.status" /></template>
          </Column>
          <Column field="residentCount" header="Moradores" class="col-money" filter-field="_residents" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
          <Column header="Total das contas" class="col-money" filter-field="_total" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ formatCurrency(data.totalExpenses) }}</template>
          </Column>
          <Column header="Publicado em" filter-field="_published" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ formatDateTime(data.publishedAt) }}</template>
          </Column>
          <Column header-style="width: 8rem">
            <template #body="{ data }">
              <Button :label="data.status === 'Published' ? 'Conferir' : 'Abrir'" size="small" text @click.stop="goTo(data)" />
            </template>
          </Column>
        </DataTable>

        <template v-if="residentMonths.length">
          <div class="panel-header spaced">
            <div>
              <h2>Quanto cada um pagou</h2>
              <p>Últimos meses publicados. Valor negativo é reembolso da rep.</p>
            </div>
          </div>
          <DataTable :value="residentRows" data-key="name" size="small" scrollable class="keep-table" v-model:filters="gridFilters" filter-display="row">
            <Column field="name" header="Morador" frozen filter-field="name" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
            <Column v-for="month in residentMonths" :key="month" :header="shortMonth(month)" class="col-money">
              <template #body="{ data }">
                <span v-if="data.byMonth[month] === undefined" class="muted">—</span>
                <span v-else :class="data.byMonth[month] < 0 ? 'is-refund' : ''">{{ formatCurrency(data.byMonth[month]) }}</span>
              </template>
            </Column>
          </DataTable>
        </template>
      </TabPanel>

      <TabPanel value="timeline">
        <p class="muted intro">Cada linha é um morador, do primeiro ao último aluguel. Passe o mouse num mês para ver o valor.</p>
        <ResidentTimeline :stays="stays" />
      </TabPanel>

      <TabPanel value="residents">
        <p class="muted intro">Do primeiro ao último aluguel de cada um. Clique numa linha para ver mês a mês.</p>
        <DataTable v-model:expanded-rows="expanded" :value="stayRows" data-key="residentId" size="small" row-hover v-model:filters="stayFilters" filter-display="row">
          <template #empty>Ninguém ainda: publique um mês ou importe a planilha antiga.</template>
          <Column expander header-style="width: 3rem" />
          <Column field="name" header="Morador" sortable filter-field="name" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
          <Column header="Situação" filter-field="_status" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">
              <Tag :value="data.isActive ? 'Mora na rep' : 'Saiu'" :severity="data.isActive ? 'success' : 'secondary'" />
            </template>
          </Column>
          <Column header="Período" filter-field="_period" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ formatMonth(data.firstMonth) }} a {{ formatMonth(data.lastMonth) }}</template>
          </Column>
          <Column header="Tempo" field="monthCount" sortable filter-field="_time" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ stayLength(data) }}</template>
          </Column>
          <Column header="Total pago" class="col-money" field="totalPaid" sortable filter-field="_paid" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">
              {{ formatCurrency(data.totalPaid) }}
              <span v-if="data.totalPaid < data.totalDue" class="is-owing"> (falta {{ formatCurrency(data.totalDue - data.totalPaid) }})</span>
            </template>
          </Column>
          <template #expansion="{ data }">
            <div class="stay-months">
              <span v-for="month in (data as ResidentStay).months" :key="month.referenceMonth" class="stay-month">
                <span class="muted">{{ shortMonth(month.referenceMonth) }}</span>
                <span class="money" :class="month.paid !== null && month.paid < month.amountDue ? 'is-owing' : ''">{{ formatCurrency(month.amountDue) }}</span>
              </span>
            </div>
          </template>
        </DataTable>
      </TabPanel>
    </TabPanels>
  </Tabs>
</template>

<style scoped>
.tabs-panel {
  padding: 0.5rem 0.5rem 1rem;
}

.spaced {
  margin-top: 2rem;
}

.intro {
  margin-bottom: 0.75rem;
}

.stay-months {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(7rem, 1fr));
  gap: 0.5rem 1rem;
  padding: 0.5rem 0.75rem;
}

.stay-month {
  display: flex;
  flex-direction: column;
  font-size: 0.9rem;
}
</style>
