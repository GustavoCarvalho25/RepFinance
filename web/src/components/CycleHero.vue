<script setup lang="ts">
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import type { BillingPeriod, Settlement } from '../types/api'
import { formatCurrency, monthName } from '../utils/format'

/**
 * The first thing on the dashboard: where the house is in its monthly cycle.
 *   left  → the published month waiting for payments (one dot per resident, filled when they paid);
 *   right → the month whose bills are being gathered.
 */
const props = defineProps<{
  awaiting: Settlement | null
  gathering: BillingPeriod | null
  nextToOpen: string
}>()
const emit = defineEmits<{ open: [] }>()
const router = useRouter()

const paidCount = computed(() => props.awaiting?.residents.filter((r) => r.balance === 0).length ?? 0)
const missing = computed(() =>
  (props.awaiting?.residents ?? []).filter((r) => r.balance > 0).reduce((sum, r) => sum + r.balance, 0),
)
const unpaidBills = computed(() => props.awaiting?.bills.filter((b) => !b.paidOn).length ?? 0)

function dotState(balance: number, amountDue: number) {
  if (balance === 0) return amountDue < 0 ? 'refunded' : 'paid'
  return balance < 0 ? 'refund' : 'owing'
}
</script>

<template>
  <section class="cycle" aria-label="Situação do mês">
    <div v-if="awaiting" class="cycle-card awaiting">
      <p class="cycle-step">{{ monthName(awaiting.referenceMonth) }}, aguardando pagamentos</p>
      <h2 class="cycle-headline">
        <span class="money">{{ paidCount }}</span> de {{ awaiting.residents.length }} pagaram
      </h2>

      <ul class="dots" aria-label="Moradores">
        <li
          v-for="resident in awaiting.residents"
          :key="resident.residentId"
          v-tooltip.top="resident.residentName"
          class="dot"
          :class="dotState(resident.balance, resident.amountDue)"
          :aria-label="`${resident.residentName}: ${resident.balance === 0 ? 'quitado' : resident.balance > 0 ? 'falta pagar' : 'rep precisa devolver'}`"
        />
      </ul>

      <p class="cycle-detail">
        <template v-if="missing > 0">Faltam <strong class="money">{{ formatCurrency(missing) }}</strong>. </template>
        <template v-if="unpaidBills > 0">{{ unpaidBills }} conta(s) sem baixa.</template>
        <template v-if="awaiting.isSettled">Tudo certo: dá para fechar o mês.</template>
      </p>
      <Button label="Conferir" icon="pi pi-check-square" @click="router.push({ name: 'settlement', params: { month: awaiting.referenceMonth } })" />
    </div>

    <div class="cycle-card gathering">
      <template v-if="gathering">
        <p class="cycle-step">{{ monthName(gathering.referenceMonth) }}, juntando as contas</p>
        <h2 class="cycle-headline">
          <span class="money">{{ formatCurrency(gathering.totalExpenses) }}</span>
        </h2>
        <p class="cycle-detail">
          {{ gathering.expenses.length }} despesa(s) lançada(s).
          <strong v-if="gathering.pendingExpenses.length">
            {{ gathering.pendingExpenses.length }} conta(s) esperando valor: {{ gathering.pendingExpenses.map((p) => p.description).join(', ') }}.
          </strong>
        </p>
        <Button label="Continuar fechamento" severity="secondary" @click="router.push({ name: 'closing', params: { month: gathering.referenceMonth } })" />
      </template>
      <template v-else>
        <p class="cycle-step">Próximo passo</p>
        <h2 class="cycle-headline">Abrir {{ monthName(nextToOpen) }}</h2>
        <p class="cycle-detail">As contas fixas e os moradores vêm do mês anterior.</p>
        <Button label="Abrir mês" icon="pi pi-plus" severity="secondary" @click="emit('open')" />
      </template>
    </div>
  </section>
</template>

<style scoped>
.cycle {
  display: grid;
  grid-template-columns: 1.4fr 1fr;
  gap: 1.25rem;
  margin-bottom: 1.25rem;
}

.cycle-card {
  border-radius: var(--radius-panel);
  padding: 1.5rem 1.75rem;
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 0.75rem;
}

.awaiting {
  background: var(--brand-strong);
  color: #fff;
}

.gathering {
  background: var(--surface);
  border: 1px solid var(--line);
}

.gathering:only-child {
  grid-column: 1 / -1;
}

.cycle-step {
  font-weight: 600;
  opacity: 0.85;
}

.cycle-headline {
  font-size: 2.6rem;
  font-weight: 700;
  letter-spacing: -0.03em;
}

.cycle-detail {
  max-width: 52ch;
}

.awaiting .cycle-detail {
  color: #e6d9f2;
}

.gathering .cycle-detail {
  color: var(--ink-soft);
}

.dots {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  list-style: none;
  margin: 0.25rem 0;
  padding: 0;
}

.dot {
  width: 1.4rem;
  height: 1.4rem;
  border-radius: 50%;
  border: 2px solid rgb(255 255 255 / 0.55);
}

.dot.paid {
  background: #fff;
  border-color: #fff;
}

.dot.refunded {
  background: #a5d8ff;
  border-color: #a5d8ff;
}

.dot.refund {
  border-color: #a5d8ff;
  border-style: dashed;
}

.awaiting :deep(.p-button) {
  background: #fff;
  border-color: #fff;
  color: var(--brand-strong);
}

@media (max-width: 900px) {
  .cycle {
    grid-template-columns: 1fr;
  }

  .cycle-headline {
    font-size: 2rem;
  }
}
</style>
