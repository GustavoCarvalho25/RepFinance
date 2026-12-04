<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Select from 'primevue/select'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import StatementFilePicker from '../StatementFilePicker.vue'
import { historyApi, type ImportChoices } from '../../api/history'
import { residentsApi } from '../../api/settings'
import ColumnFilter from '../ColumnFilter.vue'
import { useTableFilters } from '../../composables/useTableFilters'
import { useAction } from '../../composables/useAction'
import type { ExpenseCategory, ImportPreview, ImportResult, Resident } from '../../types/api'
import { categoryLabels as categoryLabelsMap, categoryOptions, formatCurrency, formatMonth } from '../../utils/format'
import { groupsOf, rootOf, suggestionFor, targetKey, toMappings, type AliasRow } from '../../utils/aliases'

const { busy, run } = useAction()
const file = ref<File | null>(null)
const preview = ref<ImportPreview | null>(null)
const result = ref<ImportResult | null>(null)
const residents = ref<Resident[]>([])

interface NameRow extends AliasRow {
  months: string
}
const names = ref<NameRow[]>([])
const kitty = ref<number | null>(null)
const kittyFrom = ref<string | null>(null)
const monthOptions = computed(() =>
  (preview.value?.months ?? []).filter((m) => m.outcome === 'Closed').map((m) => ({ value: m.referenceMonth, label: formatMonth(m.referenceMonth) })),
)
const categories = ref<{ description: string; count: number; total: number; category: ExpenseCategory }[]>([])

onMounted(async () => {
  residents.value = (await run(residentsApi.list)) ?? []
})

const actionOptions = [
  { value: 'New', label: 'Novo morador' },
  { value: 'Same', label: 'Mesma pessoa que…' },
  { value: 'Resident', label: 'Morador já cadastrado' },
  { value: 'House', label: 'Conta da rep' },
]

/** Other rows a nickname can join (not itself, not the house account). */
function joinOptions(row: NameRow) {
  return names.value.filter((other) => other.name !== row.name && rootOf(other, names.value).action !== 'House').map((other) => other.name)
}

function join(row: NameRow, target: string) {
  row.action = 'Same'
  row.sameAs = target
}

const groups = computed(() => groupsOf(names.value))

/** "junto com Bus, Gus" next to each member of a group */
function mates(row: NameRow) {
  const key = targetKey(row, names.value)
  return groups.value.find((g) => g.key === key)?.members.filter((m) => m !== row.name) ?? []
}

const conflicts = computed(() => groups.value.flatMap((g) => g.conflicts))

/** New residents that will be created, with the nicknames each one gathers */
const toCreate = computed(() =>
  groups.value
    .filter((g) => g.key.startsWith('new:'))
    .map((g) => {
      const first = names.value.find((n) => n.name === g.members[0])
      const root = first ? rootOf(first, names.value) : null
      return { name: root?.newName.trim() || g.members[0] || '', members: g.members }
    }),
)

async function read(selected: File) {
  file.value = selected
  result.value = null
  const loaded = await run(() => historyApi.previewImport(selected))
  if (!loaded) return

  preview.value = loaded
  kitty.value = loaded.kittyPerResident ?? 0
  kittyFrom.value = loaded.kittyFrom
  names.value = loaded.names.map((n) => ({
    name: n.name,
    months: n.firstMonth && n.lastMonth ? `${formatMonth(n.firstMonth)} a ${formatMonth(n.lastMonth)} (${n.monthCount})` : '—',
    action: n.suggestedAction,
    residentId: n.suggestedResidentId,
    newName: n.name,
    sameAs: null,
    rentMonths: n.rentMonths,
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

const newResidents = computed(() => toCreate.value.length)
const invalid = computed(() => names.value.some((n) => targetKey(n, names.value) === null))

async function importNow() {
  if (!file.value || !preview.value) return
  const selectedFile = file.value
  const choices: ImportChoices = {
    names: toMappings(names.value),
    categories: categories.value.map((c) => ({ description: c.description, category: c.category })),
    kittyPerResident: kitty.value ?? 0,
    kittyFrom: kittyFrom.value,
  }
  const imported = await run(() => historyApi.importSpreadsheet(selectedFile, choices), 'Planilha importada')
  if (imported) {
    result.value = imported
    preview.value = null
  }
}

const nameFilters = useTableFilters('name', 'months')

/** The table shows copies (with filter text), so the choice is written back to the original row. */
function setCategory(description: string, category: ExpenseCategory) {
  const row = categories.value.find((c) => c.description === description)
  if (row) row.category = category
}
const categoryFilters = useTableFilters('description', '_count', '_total', '_category')
const categoryRows = computed(() =>
  categories.value.map((c) => ({ ...c, _count: String(c.count), _total: formatCurrency(c.total), _category: categoryLabelsMap[c.category] })),
)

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
        A planilha usa apelidos que mudam. Para juntar apelidos da mesma pessoa, escolha "Mesma pessoa que…" ou digite o mesmo
        nome nos dois. Quem pagou uma conta da rep e não é morador pode virar "Conta da rep".
      </p>
      <Message v-for="conflict in conflicts" :key="`${conflict.first}-${conflict.second}`" severity="warn" :closable="false">
        {{ conflict.first }} e {{ conflict.second }} pagaram aluguel no mesmo mês
        ({{ conflict.months.map(formatMonth).join(', ') }}). Se forem mesmo a mesma pessoa, os valores desses meses serão somados.
      </Message>
      <DataTable :value="names" data-key="name" size="small" scrollable scroll-height="420px" v-model:filters="nameFilters" filter-display="row">
        <Column header="Na planilha" filter-field="name" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <div class="name-cell">
              <span>{{ data.name }}</span>
              <Tag v-if="mates(data).length" :value="`junto com ${mates(data).join(', ')}`" severity="info" />
              <button
                v-else-if="suggestionFor(data, names)"
                type="button"
                class="suggest"
                @click="join(data, suggestionFor(data, names)!.name)"
              >
                Parece ser {{ suggestionFor(data, names)!.name }}. Juntar
              </button>
            </div>
          </template>
        </Column>
        <Column field="months" header="Aparece em" filter-field="months" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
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
            <Select
              v-else-if="data.action === 'Same'"
              v-model="data.sameAs"
              :options="joinOptions(data)"
              placeholder="Escolha o apelido"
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
      <h3>Caixinha e multas</h3>
      <p class="muted">
        A aba 4 guarda só a parte de cada um nas contas. O que a pessoa transferiu foi o TOTAL da aba 3: essa parte + caixinha
        + multas − o que ela comprou para a rep. Para o histórico ficar igual ao que entrou na conta, a caixinha é somada em
        cada mês a partir do mês escolhido.
        <template v-if="preview.fineCount"> {{ preview.fineCount }} multa(s) da aba 1 também entram.</template>
      </p>
      <div class="kitty-row">
        <div class="field">
          <label for="import-kitty">Caixinha por morador</label>
          <InputNumber v-model="kitty" input-id="import-kitty" mode="currency" currency="BRL" locale="pt-BR" :min="0" />
        </div>
        <div class="field">
          <label for="import-kitty-from">Cobrada a partir de</label>
          <Select v-model="kittyFrom" input-id="import-kitty-from" :options="monthOptions" option-label="label" option-value="value" filter />
        </div>
      </div>
    </section>

    <section v-if="preview.rooms.length">
      <h3>Quartos e moradores atuais</h3>
      <p class="muted">
        Da aba 3. Os quartos são criados (ou têm nota e vagas atualizadas) e os moradores entram nos quartos do mês aberto,
        pronto para conferir e publicar.
        <template v-if="preview.sharedAreaPercent !== null">Área comum: {{ preview.sharedAreaPercent }}%.</template>
        <template v-if="preview.kittyPerResident !== null"> Caixinha: {{ formatCurrency(preview.kittyPerResident) }}.</template>
      </p>
      <DataTable :value="preview.rooms" data-key="name" size="small">
        <Column field="name" header="Quarto">
          <template #body="{ data }">
            {{ data.name }} <Tag v-if="data.exists" value="já cadastrado" severity="secondary" />
          </template>
        </Column>
        <Column header="Nota" class="col-money">
          <template #body="{ data }">{{ String(data.score).replace('.', ',') }}</template>
        </Column>
        <Column field="capacity" header="Vagas" class="col-money" />
        <Column header="Moradores">
          <template #body="{ data }">{{ data.residents.join(', ') || '—' }}</template>
        </Column>
      </DataTable>
    </section>

    <section v-if="toCreate.length">
      <h3>Moradores que serão criados</h3>
      <ul class="to-create">
        <li v-for="person in toCreate" :key="person.name">
          <strong>{{ person.name }}</strong>
          <span v-if="person.members.length > 1" class="muted"> ({{ person.members.join(', ') }})</span>
        </li>
      </ul>
    </section>

    <section>
      <h3>Categorias das despesas</h3>
      <p class="muted">Sugeridas pelas regras do extrato e por palavras comuns. Ajuste o que estiver errado.</p>
      <DataTable :value="categoryRows" data-key="description" size="small" scrollable scroll-height="420px" v-model:filters="categoryFilters" filter-display="row">
        <Column field="description" header="Na planilha" filter-field="description" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column field="count" header="Vezes" class="col-money" filter-field="_count" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column header="Total" class="col-money" filter-field="_total" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatCurrency(data.total) }}</template>
        </Column>
        <Column header="Categoria" filter-field="_category" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <Select
              :model-value="data.category"
              :options="categoryOptions"
              option-label="label"
              option-value="value"
              size="small"
              @update:model-value="(value: ExpenseCategory) => setCategory(data.description, value)"
            />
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

.name-cell {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.4rem;
}

.suggest {
  border: 0;
  background: var(--jabuticaba-soft);
  color: var(--jabuticaba);
  border-radius: 999px;
  padding: 0.15rem 0.6rem;
  font: inherit;
  font-size: 0.82rem;
  cursor: pointer;
}

.suggest:hover {
  background: #ebdff4;
}

.kitty-row {
  display: flex;
  flex-wrap: wrap;
  gap: 1rem;
  margin-top: 0.75rem;
}

.to-create {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem 1.5rem;
  list-style: none;
  padding: 0;
  margin: 0.5rem 0 0;
}

.stack > section + section {
  margin-top: 2rem;
}
</style>
