<script setup lang="ts">
import { computed } from 'vue'
import type { Statement } from '../types/api'
import { formatCurrency } from '../utils/format'

const props = defineProps<{ statements: Statement[]; isPreview: boolean }>()

const totals = computed(() => {
  const sum = (pick: (s: Statement) => number) => props.statements.reduce((total, s) => total + pick(s), 0)
  return {
    rentSubtotal: sum((s) => s.rentSubtotal),
    kitty: sum((s) => s.kitty),
    fines: sum((s) => s.fines),
    reimbursements: sum((s) => s.reimbursements),
    discounts: sum((s) => s.discounts),
    amountDue: sum((s) => s.amountDue),
  }
})
</script>

<template>
  <section class="card">
    <header class="card-header">
      <h2>Quanto cada um paga</h2>
      <span v-if="isPreview" class="hint">Prévia: os valores mudam conforme você lança despesas</span>
    </header>

    <p v-if="statements.length === 0" class="empty">
      Adicione moradores aos quartos (com nota maior que zero) para ver o cálculo.
    </p>

    <div v-else class="table-wrapper">
      <table>
        <thead>
          <tr>
            <th>Morador</th>
            <th>Quarto</th>
            <th class="number">Área comum</th>
            <th class="number">Quarto</th>
            <th class="number">Contas</th>
            <th class="number">Subtotal</th>
            <th class="number">Caixinha</th>
            <th class="number">Multas</th>
            <th class="number">Reembolsos</th>
            <th class="number">Descontos</th>
            <th class="number">A pagar</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in statements" :key="s.residentId">
            <td>{{ s.residentName }}</td>
            <td class="muted">{{ s.roomName }}</td>
            <td class="number">{{ formatCurrency(s.sharedAreaShare) }}</td>
            <td class="number">{{ formatCurrency(s.roomShare) }}</td>
            <td class="number">{{ formatCurrency(s.expensesShare) }}</td>
            <td class="number">{{ formatCurrency(s.rentSubtotal) }}</td>
            <td class="number">{{ formatCurrency(s.kitty) }}</td>
            <td class="number" :class="{ negative: s.fines > 0 }">{{ formatCurrency(s.fines) }}</td>
            <td class="number" :class="{ positive: s.reimbursements > 0 }">−{{ formatCurrency(s.reimbursements) }}</td>
            <td class="number" :class="{ positive: s.discounts > 0 }">−{{ formatCurrency(s.discounts) }}</td>
            <td class="number strong">{{ formatCurrency(s.amountDue) }}</td>
          </tr>
        </tbody>
        <tfoot>
          <tr>
            <td colspan="5">Total ({{ statements.length }} moradores)</td>
            <td class="number">{{ formatCurrency(totals.rentSubtotal) }}</td>
            <td class="number">{{ formatCurrency(totals.kitty) }}</td>
            <td class="number">{{ formatCurrency(totals.fines) }}</td>
            <td class="number">−{{ formatCurrency(totals.reimbursements) }}</td>
            <td class="number">−{{ formatCurrency(totals.discounts) }}</td>
            <td class="number strong">{{ formatCurrency(totals.amountDue) }}</td>
          </tr>
        </tfoot>
      </table>
    </div>
  </section>
</template>
