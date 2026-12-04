<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { billingPeriodsApi } from '../api/billingPeriods'
import { residentsApi } from '../api/residents'
import { roomsApi } from '../api/rooms'
import AdjustmentsPanel from '../components/AdjustmentsPanel.vue'
import ExpensesPanel from '../components/ExpensesPanel.vue'
import OccupanciesPanel from '../components/OccupanciesPanel.vue'
import StatementsTable from '../components/StatementsTable.vue'
import StatusBadge from '../components/StatusBadge.vue'
import WhatsAppDialog from '../components/WhatsAppDialog.vue'
import { useAction } from '../composables/useAction'
import type { BillingPeriod, Resident, Room } from '../types/api'
import { formatCurrency, formatDateTime, formatMonth } from '../utils/format'

// Filled by the router: /competencias/2026-09 → month = "2026-09"
const props = defineProps<{ month: string }>()

const { busy, run } = useAction()
const period = ref<BillingPeriod | null>(null)
const residents = ref<Resident[]>([])
const rooms = ref<Room[]>([])
const showWhatsApp = ref(false)

async function load() {
  const result = await run(() =>
    Promise.all([billingPeriodsApi.get(props.month), residentsApi.list(), roomsApi.list()]),
  )
  if (result) [period.value, residents.value, rooms.value] = result
}

function onUpdated(updated: BillingPeriod) {
  period.value = updated
}

async function publish() {
  if (!window.confirm(`Publicar ${formatMonth(props.month)}? Os valores ficam congelados.`)) return
  const updated = await run(() => billingPeriodsApi.publish(props.month), 'Mês publicado')
  if (updated) {
    period.value = updated
    showWhatsApp.value = true
  }
}

async function reopen() {
  if (!window.confirm('Reabrir o mês para corrigir? As cobranças publicadas serão recalculadas ao publicar de novo.')) return
  const updated = await run(() => billingPeriodsApi.reopen(props.month), 'Mês reaberto')
  if (updated) period.value = updated
}

watch(() => props.month, load, { immediate: true })
</script>

<template>
  <RouterLink to="/competencias" class="back">← Competências</RouterLink>

  <template v-if="period">
    <div class="page-header">
      <div>
        <h1>{{ formatMonth(period.referenceMonth) }} <StatusBadge :status="period.status" /></h1>
        <p v-if="period.publishedAt" class="muted">Publicado em {{ formatDateTime(period.publishedAt) }}</p>
      </div>
      <div class="actions">
        <button v-if="period.status === 'Open'" type="button" class="primary" :disabled="busy" @click="publish">
          Publicar mês
        </button>
        <template v-else-if="period.status === 'Published'">
          <button type="button" :disabled="busy" @click="reopen">Reabrir</button>
          <button type="button" class="primary" @click="showWhatsApp = true">Mensagem do WhatsApp</button>
        </template>
      </div>
    </div>

    <div class="stats">
      <div class="stat">
        <span class="stat-label">Aluguel</span>
        <span class="stat-value">{{ formatCurrency(period.rent) }}</span>
      </div>
      <div class="stat">
        <span class="stat-label">Contas e compras</span>
        <span class="stat-value">{{ formatCurrency(period.sharedExpenses) }}</span>
      </div>
      <div class="stat">
        <span class="stat-label">Total de despesas</span>
        <span class="stat-value">{{ formatCurrency(period.totalExpenses) }}</span>
      </div>
      <div class="stat">
        <span class="stat-label">A receber</span>
        <span class="stat-value">{{ formatCurrency(period.totalDue) }}</span>
      </div>
      <div class="stat">
        <span class="stat-label">Regras</span>
        <span class="stat-value small">
          {{ period.sharedAreaPercent }}% área comum · caixinha {{ formatCurrency(period.kittyPerResident) }}
        </span>
      </div>
    </div>

    <StatementsTable :statements="period.statements" :is-preview="period.statementsArePreview" />

    <div class="grid-2">
      <OccupanciesPanel :period="period" :residents="residents" :rooms="rooms" @updated="onUpdated" />
      <AdjustmentsPanel :period="period" @updated="onUpdated" />
    </div>

    <ExpensesPanel :period="period" @updated="onUpdated" />

    <WhatsAppDialog v-if="showWhatsApp" :month="period.referenceMonth" @close="showWhatsApp = false" />
  </template>

  <p v-else-if="!busy" class="empty">Competência não encontrada.</p>
</template>
