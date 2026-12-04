<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Select from 'primevue/select'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import StatementFilePicker from '../StatementFilePicker.vue'
import { historyApi, type ImportChoices } from '../../api/history'
import { residentsApi } from '../../api/settings'
import { useAction } from '../../composables/useAction'
import type { ExpenseCategory, ImportAction, ImportPreview, ImportResult, Resident } from '../../types/api'
import { categoryOptions, formatCurrency, formatMonth } from '../../utils/format'

const { busy, run } = useAction()
const file = ref<File | null>(null)
const preview = ref<ImportPreview | null>(null)
const result = ref<ImportResult | null>(null)
const residents = ref<Resident[]>([])

interface NameRow {
  name: string
  months: string
  action: ImportAction
  residentId: string | null
  newName: string
}
const names = ref<NameRow[]>([])
const categories = ref<{ description: string; count: number; total: number; category: ExpenseCategory }[]>([])

onMounted(async () => {
  residents.value = (await run(residentsApi.list)) ?? []
})

const actionOptions = [
  { value: 'New', label: 'Novo morador' },
  { value: 'Resident', label: 'Morador já cadastrado' },
  { value: 'House', label: 'Conta da rep' },
]

async function read(selected: File) {
  file.value = selected
  result.value = null
  const loaded = await run(() => historyApi.previewImport(selected))
  if (!loaded) return

  preview.value = loaded
  names.value = loaded.names.map((n) => ({
    name: n.name,
    months: n.firstMonth && n.lastMonth ? `${formatMonth(n.firstMonth)} a ${formatMonth(n.lastMonth)} (${n.monthCount})` : '—',
    action: n.suggestedAction,
    residentId: n.suggestedResidentId,
    newName: n.name,
  }))
  categories.value = loaded.descriptions.map((d) => ({ description: d.description, count: d.count, total: d.total, category: d.suggestedCategory }))
}

const counts = computed(() => {
  const months = preview.value?.months ?? []
  return {
    closed: months.filter((m) => m.outcome === 'Closed').length,
    open: months.filter((m) => m.outcome === 'Open').length,
    exists: months.filter((m) => m.outcome === 'Exists').length,
  }
})

const newResidents = computed(() => new Set(names.value.filter((n) => n.action === 'New').map((n) => n.newName.trim().toLowerCase())).size)
const invalid = computed(() => names.value.some((n) => (n.action === 'Resident' && !n.residentId) || (n.action === 'New' && !n.newName.trim())))

async function importNow() {
  if (!file.value || !preview.value) return
  const selectedFile = file.value
  const choices: ImportChoices = {
    names: names.value.map((n) => ({
      name: n.name,
      action: n.action,
      residentId: n.action === 'Resident' ? n.residentId : null,
      newName: n.action === 'New' ? n.newName.trim() : null,
    })),
    categories: categories.value.map((c) => ({ description: c.description, category: c.category })),
  }
  const imported = await run(() => historyApi.importSpreadsheet(selectedFile, choices), 'Planilha importada')
  if (imported) {
    result.value = imported
    preview.value = null
  }
}
</script>

<template>
  <div class="panel-header">
    <p>
      Traz o histórico da planilha antiga: quanto cada um pagou (aba 4) e as despesas de cada mês (aba 1). Meses que já
      existem aqui não são alterados. No Google Sheets: Arquivo → Fazer download → Microsoft Excel (.xlsx).
    </p>
    <StatementFilePicker label="Escolher planilha" accept=".xlsx" :loading="busy && !preview" @selected="read" />
  </div>

  <Message v-if="result" severity="success" :closable="false">
    {{ result.closedMonths }} mês(es) fechados e {{ result.openMonths }} aberto(s) importados.
    <template v-if="result.createdResidents.length"> Moradores criados: {{ result.createdResidents.join(', ') }}.</template>
    <template v-if="result.skippedMonths.length"> {{ result.skippedMonths.length }} mês(es) já existiam e ficaram como estavam.</template>
  </Message>

  <div v-if="preview" class="stack">
    <section>
      <h3>O que vai entrar</h3>
      <p class="muted">
        <template v-if="preview.paymentsFrom">Pagamentos de {{ formatMonth(preview.paymentsFrom) }} a {{ formatMonth(preview.paymentsTo!) }}. </template>
        <template v-if="preview.expensesFrom">Despesas de {{ formatMonth(preview.expensesFrom) }} a {{ formatMonth(preview.expensesTo!) }}.</template>
      </p>
      <dl class="totals">
        <div><dt>Meses fechados</dt><dd>{{ counts.closed }}</dd></div>
        <div><dt>Meses abertos</dt><dd>{{ counts.open }}</dd></div>
        <div><dt>Já existem (ficam como estão)</dt><dd>{{ counts.exists }}</dd></div>
        <div><dt>Moradores novos</dt><dd>{{ newResidents }}</dd></div>
      </dl>
      <p v-if="counts.open" class="muted">
        Mês aberto é o que tem despesas mas ainda não tem quanto cada um pagou: termine no Fechamento (coloque os moradores e
        confira quem pagou cada compra, que vem escrito na descrição).
      </p>
    </section>

    <Message v-for="warning in preview.warnings" :key="warning" severity="warn" :closable="false">{{ warning }}</Message>

    <section>
      <h3>Quem é quem</h3>
      <p class="muted">
        A planilha usa apelidos que mudam. Junte grafias diferentes da mesma pessoa usando o mesmo nome (ou o mesmo morador).
        Quem pagou do próprio bolso uma conta da rep e não mora aqui pode virar "Conta da rep".
      </p>
      <DataTable :value="names" data-key="name" size="small" scrollable scroll-height="420px">
        <Column field="name" header="Na planilha" />
        <Column field="months" header="Aparece em" />
        <Column header="Vira">
          <template #body="{ data }">
            <Select v-model="data.action" :options="actionOptions" option-label="label" option-value="value" size="small" />
          </template>
        </Column>
        <Column header="Morador">
          <template #body="{ data }">
            <Select
              v-if="data.action === 'Resident'"
              v-model="data.residentId"
              :options="residents"
              option-label="name"
              option-value="id"
              placeholder="Escolha"
              filter
              size="small"
            />
            <InputText v-else-if="data.action === 'New'" v-model="data.newName" size="small" :aria-label="`Nome para ${data.name}`" />
            <span v-else class="muted">—</span>
          </template>
        </Column>
      </DataTable>
    </section>

    <section>
      <h3>Categorias das despesas</h3>
      <p class="muted">Sugeridas pelas regras do extrato e por palavras comuns. Ajuste o que estiver errado.</p>
      <DataTable :value="categories" data-key="description" size="small" scrollable scroll-height="420px">
        <Column field="description" header="Na planilha" />
        <Column field="count" header="Vezes" class="col-money" />
        <Column header="Total" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.total) }}</template>
        </Column>
        <Column header="Categoria">
          <template #body="{ data }">
            <Select v-model="data.category" :options="categoryOptions" option-label="label" option-value="value" size="small" />
          </template>
        </Column>
      </DataTable>
    </section>

    <div class="actions end">
      <Button label="Cancelar" text @click="preview = null" />
      <Button :label="`Importar ${counts.closed + counts.open} mês(es)`" icon="pi pi-download" :loading="busy" :disabled="invalid || counts.closed + counts.open === 0" @click="importNow" />
    </div>
  </div>
</template>

<style scoped>
h3 {
  margin-bottom: 0.35rem;
}

.end {
  justify-content: flex-end;
}

.stack > section + section {
  margin-top: 2rem;
}
</style>
