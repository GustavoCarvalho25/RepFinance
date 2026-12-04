<script setup lang="ts">
import { computed, reactive } from 'vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import { useNotifications } from '../stores/notifications'
import type { BillingPeriod, ExpenseCategory } from '../types/api'
import { categoryLabels, formatCurrency, parseAmount } from '../utils/format'

const props = defineProps<{ period: BillingPeriod }>()
const emit = defineEmits<{ updated: [period: BillingPeriod] }>()

const { busy, run } = useAction()
const notifications = useNotifications()

const categories = Object.keys(categoryLabels) as ExpenseCategory[]
const editable = computed(() => props.period.status === 'Open')

const form = reactive({
  category: 'Groceries' as ExpenseCategory,
  description: '',
  amount: '',
  paidByResidentId: '' as string,
})

async function add() {
  const amount = parseAmount(form.amount)
  if (!Number.isFinite(amount) || amount <= 0) {
    notifications.error('Informe um valor maior que zero.')
    return
  }

  const updated = await run(
    () =>
      billingPeriodsApi.addExpense(props.period.referenceMonth, {
        category: form.category,
        description: form.description.trim() || categoryLabels[form.category],
        amount,
        paidByResidentId: form.paidByResidentId || null,
      }),
    'Despesa lançada',
  )

  if (updated) {
    emit('updated', updated)
    form.description = ''
    form.amount = ''
    form.paidByResidentId = ''
  }
}

async function remove(expenseId: string) {
  const updated = await run(() => billingPeriodsApi.removeExpense(props.period.referenceMonth, expenseId), 'Despesa removida')
  if (updated) emit('updated', updated)
}
</script>

<template>
  <section class="card">
    <header class="card-header">
      <h2>Despesas do mês</h2>
      <span class="hint">{{ formatCurrency(period.totalExpenses) }} em {{ period.expenses.length }} lançamentos</span>
    </header>

    <form v-if="editable" class="inline-form" @submit.prevent="add">
      <select v-model="form.category" aria-label="Categoria">
        <option v-for="c in categories" :key="c" :value="c">{{ categoryLabels[c] }}</option>
      </select>
      <input v-model="form.description" type="text" placeholder="Descrição (opcional)" aria-label="Descrição" />
      <input v-model="form.amount" type="text" inputmode="decimal" placeholder="Valor (ex: 35,10)" required aria-label="Valor" class="amount" />
      <select v-model="form.paidByResidentId" aria-label="Quem pagou">
        <option value="">Conta da casa (Itaú)</option>
        <option v-for="o in period.occupancies" :key="o.residentId" :value="o.residentId">Pago por {{ o.residentName }}</option>
      </select>
      <button type="submit" class="primary" :disabled="busy">Lançar</button>
    </form>
    <p v-if="editable" class="hint">
      Quando um morador paga do próprio bolso, escolha o nome dele: o valor vira reembolso na cobrança dele.
    </p>

    <p v-if="period.expenses.length === 0" class="empty">Nenhuma despesa lançada ainda.</p>

    <div v-else class="table-wrapper">
      <table>
        <thead>
          <tr>
            <th>Categoria</th>
            <th>Descrição</th>
            <th>Pago por</th>
            <th class="number">Valor</th>
            <th v-if="editable"></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="e in period.expenses" :key="e.id">
            <td>{{ categoryLabels[e.category] }}</td>
            <td>{{ e.description }}</td>
            <td :class="{ muted: !e.paidByResidentName }">{{ e.paidByResidentName ?? 'Conta da casa' }}</td>
            <td class="number">{{ formatCurrency(e.amount) }}</td>
            <td v-if="editable" class="actions">
              <button type="button" class="link danger" :disabled="busy" @click="remove(e.id)">Remover</button>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
