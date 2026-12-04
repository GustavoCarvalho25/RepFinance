<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Select from 'primevue/select'
import ToggleSwitch from 'primevue/toggleswitch'
import Tag from 'primevue/tag'
import { recurringExpensesApi, type RecurringExpenseInput } from '../../api/settings'
import { useAction } from '../../composables/useAction'
import type { ExpenseCategory, RecurringExpense } from '../../types/api'
import { categoryLabels, categoryOptions, formatCurrency } from '../../utils/format'

const confirm = useConfirm()
const { busy, run } = useAction()
const items = ref<RecurringExpense[]>([])
const dialog = ref(false)
const editing = ref<RecurringExpense | null>(null)
const form = ref<RecurringExpenseInput>({ description: '', category: 'Rent', defaultAmount: null, isActive: true })

onMounted(async () => {
  items.value = (await run(recurringExpensesApi.list)) ?? []
})

function edit(item: RecurringExpense | null) {
  editing.value = item
  form.value = item
    ? { description: item.description, category: item.category, defaultAmount: item.defaultAmount, isActive: item.isActive }
    : { description: '', category: 'Electricity', defaultAmount: null, isActive: true }
  dialog.value = true
}

async function save() {
  if (!form.value.description.trim()) return
  const input = { ...form.value, description: form.value.description.trim() }
  const saved = await run(
    () => (editing.value ? recurringExpensesApi.update(editing.value.id, input) : recurringExpensesApi.create(input)),
    'Conta fixa salva',
  )
  if (saved) {
    items.value = [...items.value.filter((i) => i.id !== saved.id), saved].sort((a, b) => a.description.localeCompare(b.description))
    dialog.value = false
  }
}

function remove(item: RecurringExpense) {
  confirm.require({
    header: 'Remover conta fixa',
    message: `Remover "${item.description}"? Meses já abertos não mudam. Se for só uma pausa, desative em vez de remover.`,
    acceptProps: { label: 'Remover', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      const removed = await run(() => recurringExpensesApi.remove(item.id).then(() => true), 'Conta fixa removida')
      if (removed) items.value = items.value.filter((i) => i.id !== item.id)
    },
  })
}
</script>

<template>
  <div class="panel-header">
    <p>
      Entram sozinhas em cada mês aberto. Sem valor padrão (luz, água), a conta aparece como pendente e você preenche o
      valor do mês.
    </p>
    <Button label="Nova conta fixa" icon="pi pi-plus" @click="edit(null)" />
  </div>

  <DataTable :value="items" data-key="id" size="small">
    <template #empty>Nenhuma conta fixa. Comece pelo aluguel.</template>
    <Column field="description" header="Conta" sortable />
    <Column header="Categoria">
      <template #body="{ data }">{{ categoryLabels[data.category as ExpenseCategory] }}</template>
    </Column>
    <Column header="Valor padrão" class="col-money">
      <template #body="{ data }">
        <span v-if="data.defaultAmount !== null">{{ formatCurrency(data.defaultAmount) }}</span>
        <span v-else class="muted">preencher todo mês</span>
      </template>
    </Column>
    <Column header="Situação">
      <template #body="{ data }">
        <Tag :value="data.isActive ? 'Ativa' : 'Pausada'" :severity="data.isActive ? 'success' : 'secondary'" />
      </template>
    </Column>
    <Column header-style="width: 10rem">
      <template #body="{ data }">
        <span class="actions">
          <Button label="Editar" size="small" text @click="edit(data)" />
          <Button icon="pi pi-trash" size="small" text severity="secondary" aria-label="Remover" @click="remove(data)" />
        </span>
      </template>
    </Column>
  </DataTable>

  <Dialog v-model:visible="dialog" modal :header="editing ? `Editar ${editing.description}` : 'Nova conta fixa'" :style="{ width: '28rem' }">
    <form class="form-grid" @submit.prevent="save">
      <div class="field">
        <label for="recurring-description">Nome</label>
        <InputText id="recurring-description" v-model="form.description" placeholder="Ex.: Luz, Game Pass, Fátima" autofocus />
      </div>
      <div class="field">
        <label for="recurring-category">Categoria</label>
        <Select v-model="form.category" input-id="recurring-category" :options="categoryOptions" option-label="label" option-value="value" />
      </div>
      <div class="field">
        <label for="recurring-amount">Valor padrão</label>
        <InputNumber v-model="form.defaultAmount" input-id="recurring-amount" mode="currency" currency="BRL" locale="pt-BR" :min="0" placeholder="Deixe vazio se muda todo mês" />
        <small>Vazio: a conta fica pendente em cada mês até você digitar o valor.</small>
      </div>
      <div class="check">
        <ToggleSwitch v-model="form.isActive" input-id="recurring-active" />
        <label for="recurring-active">Ativa <small>Desative para pausar sem perder o cadastro.</small></label>
      </div>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="dialog = false" />
      <Button label="Salvar" :loading="busy" @click="save" />
    </template>
  </Dialog>
</template>
