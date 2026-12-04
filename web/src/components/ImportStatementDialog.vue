<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Select from 'primevue/select'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import StatementFilePicker from './StatementFilePicker.vue'
import { bankStatementsApi, billingPeriodsApi, type ExpenseInput } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import type { BillingPeriod, ExpenseCategory, PendingExpense } from '../types/api'
import { categoryOptions, formatCurrency, formatDate } from '../utils/format'

/**
 * For the occasional purchase paid from the house account that nobody posted in the group.
 * Only debits that were never used and are not ignored by a rule are offered.
 */
const props = defineProps<{ month: string; pending: PendingExpense[] }>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ imported: [period: BillingPeriod] }>()

interface Row {
  reference: string
  date: string
  text: string
  amount: number
  category: ExpenseCategory
  description: string
  fills: string | null
}

const { busy, run } = useAction()
const rows = ref<Row[]>([])
const selected = ref<Row[]>([])
const loaded = ref(false)

watch(visible, (isVisible) => {
  if (isVisible) {
    rows.value = []
    selected.value = []
    loaded.value = false
  }
})

const pendingOptions = computed(() => [
  { value: null, label: 'Nenhuma' },
  ...props.pending.map((p) => ({ value: p.recurringExpenseId, label: p.description })),
])

async function read(file: File) {
  const statement = await run(() => bankStatementsApi.read(file))
  if (!statement) return

  rows.value = statement.lines
    .filter((line) => line.direction === 'Debit' && !line.alreadyImported && !line.ignored)
    .map((line) => ({
      reference: line.reference,
      date: line.date,
      text: `${line.type} ${line.description}`,
      amount: line.amount,
      category: line.suggestedCategory ?? 'Groceries',
      description: line.suggestedDescription,
      fills: props.pending.find((p) => p.category === line.suggestedCategory)?.recurringExpenseId ?? null,
    }))
  loaded.value = true
}

async function importSelected() {
  const expenses: ExpenseInput[] = selected.value.map((row) => ({
    category: row.category,
    description: row.description,
    amount: row.amount,
    paidByResidentId: null,
    externalReference: row.reference,
    recurringExpenseId: row.fills,
  }))
  const period = await run(() => billingPeriodsApi.addExpenses(props.month, expenses), `${expenses.length} despesa(s) lançada(s)`)
  if (period) {
    visible.value = false
    emit('imported', period)
  }
}
</script>

<template>
  <Dialog v-model:visible="visible" modal header="Lançar do extrato" :style="{ width: 'min(64rem, 95vw)' }">
    <div class="stack">
      <div class="panel-header">
        <p class="muted">
          Para o que foi pago pela conta da rep e não entrou no grupo. Envie o PDF do Itaú ou um OFX e marque as linhas.
        </p>
        <StatementFilePicker label="Escolher extrato" :loading="busy && !loaded" @selected="read" />
      </div>

      <Message v-if="loaded && rows.length === 0" severity="info" :closable="false">
        Nenhuma saída nova: tudo já foi lançado, conferido ou é ignorado por uma regra.
      </Message>

      <DataTable v-if="rows.length" v-model:selection="selected" :value="rows" data-key="reference" size="small" scrollable class="keep-table" scroll-height="50vh">
        <Column selection-mode="multiple" header-style="width: 3rem" />
        <Column header="Data">
          <template #body="{ data }">{{ formatDate(data.date) }}</template>
        </Column>
        <Column header="No extrato" field="text" />
        <Column header="Valor" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
        </Column>
        <Column header="Categoria">
          <template #body="{ data }">
            <Select v-model="data.category" :options="categoryOptions" option-label="label" option-value="value" size="small" />
          </template>
        </Column>
        <Column header="Descrição">
          <template #body="{ data }">
            <InputText v-model="data.description" size="small" />
          </template>
        </Column>
        <Column v-if="pending.length" header="Preenche a conta">
          <template #body="{ data }">
            <Select v-model="data.fills" :options="pendingOptions" option-label="label" option-value="value" size="small" />
          </template>
        </Column>
      </DataTable>
    </div>
    <template #footer>
      <Button label="Cancelar" text @click="visible = false" />
      <Button :label="`Lançar ${selected.length} linha(s)`" :disabled="selected.length === 0" :loading="busy && loaded" @click="importSelected" />
    </template>
  </Dialog>
</template>
