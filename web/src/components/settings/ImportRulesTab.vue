<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import ToggleSwitch from 'primevue/toggleswitch'
import Tag from 'primevue/tag'
import { importRulesApi, type ImportRuleInput } from '../../api/settings'
import ColumnFilter from '../ColumnFilter.vue'
import { useTableFilters } from '../../composables/useTableFilters'
import { useAction } from '../../composables/useAction'
import type { ExpenseCategory, ImportRule } from '../../types/api'
import { categoryLabels, categoryOptions } from '../../utils/format'

const confirm = useConfirm()
const { busy, run } = useAction()
const rules = ref<ImportRule[]>([])
const dialog = ref(false)
const editing = ref<ImportRule | null>(null)
const form = ref<ImportRuleInput & { description: string }>({ pattern: '', category: 'Electricity', description: '', ignore: false })

onMounted(async () => {
  rules.value = (await run(importRulesApi.list)) ?? []
})

function edit(rule: ImportRule | null) {
  editing.value = rule
  form.value = rule
    ? { pattern: rule.pattern, category: rule.category, description: rule.description ?? '', ignore: rule.ignore }
    : { pattern: '', category: 'Electricity', description: '', ignore: false }
  dialog.value = true
}

async function save() {
  const input: ImportRuleInput = {
    pattern: form.value.pattern.trim(),
    category: form.value.ignore ? 'Other' : form.value.category,
    description: form.value.ignore ? null : form.value.description.trim() || null,
    ignore: form.value.ignore,
  }
  const saved = await run(() => (editing.value ? importRulesApi.update(editing.value.id, input) : importRulesApi.create(input)), 'Regra salva')
  if (saved) {
    rules.value = [...rules.value.filter((r) => r.id !== saved.id), saved].sort((a, b) => a.pattern.localeCompare(b.pattern))
    dialog.value = false
  }
}

function remove(rule: ImportRule) {
  confirm.require({
    header: 'Remover regra',
    message: `Remover a regra "${rule.pattern}"?`,
    acceptProps: { label: 'Remover', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      const removed = await run(() => importRulesApi.remove(rule.id).then(() => true), 'Regra removida')
      if (removed) rules.value = rules.value.filter((r) => r.id !== rule.id)
    },
  })
}

const filters = useTableFilters('pattern', '_target')
const rows = computed(() =>
  rules.value.map((r) => ({ ...r, _target: r.ignore ? 'Ignorada' : `${categoryLabels[r.category]} ${r.description ?? ''}` })),
)

</script>

<template>
  <div class="panel-header">
    <p>
      Quando uma linha do extrato contém o texto, ela ganha a categoria (CPFL vira Luz). Regras de ignorar escondem
      linhas que não são conta nem pagamento, como transferências para a sua conta pessoal.
    </p>
    <Button label="Nova regra" icon="pi pi-plus" @click="edit(null)" />
  </div>

  <DataTable :value="rows" data-key="id" size="small" v-model:filters="filters" filter-display="row">
    <template #empty>Nenhuma regra. Elas também podem ser criadas na conferência.</template>
    <Column field="pattern" header="Texto no extrato" sortable filter-field="pattern" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
    <Column header="Vira" filter-field="_target" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">
        <Tag v-if="data.ignore" value="Ignorada" severity="secondary" />
        <span v-else>{{ categoryLabels[data.category as ExpenseCategory] }}<span v-if="data.description" class="muted"> como "{{ data.description }}"</span></span>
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

  <Dialog v-model:visible="dialog" modal :header="editing ? 'Editar regra' : 'Nova regra'" :style="{ width: '28rem' }">
    <form class="form-grid" @submit.prevent="save">
      <div class="field">
        <label for="rule-pattern">Texto no extrato</label>
        <InputText id="rule-pattern" v-model="form.pattern" placeholder="Ex.: CPFL, SANEAMENTO" autofocus />
        <small>Maiúsculas e acentos não importam. Mínimo de 3 letras.</small>
      </div>
      <div class="check">
        <ToggleSwitch v-model="form.ignore" input-id="rule-ignore" />
        <label for="rule-ignore">Ignorar estas linhas <small>Não viram despesa nem pagamento.</small></label>
      </div>
      <template v-if="!form.ignore">
        <div class="field">
          <label for="rule-category">Categoria</label>
          <Select v-model="form.category" input-id="rule-category" :options="categoryOptions" option-label="label" option-value="value" />
        </div>
        <div class="field">
          <label for="rule-description">Descrição da despesa</label>
          <InputText id="rule-description" v-model="form.description" placeholder="Opcional, ex.: Luz" />
        </div>
      </template>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="dialog = false" />
      <Button label="Salvar" :loading="busy" :disabled="form.pattern.trim().length < 3" @click="save" />
    </template>
  </Dialog>
</template>
