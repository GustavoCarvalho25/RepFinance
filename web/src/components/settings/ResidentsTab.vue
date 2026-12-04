<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Tag from 'primevue/tag'
import { residentsApi } from '../../api/settings'
import ColumnFilter from '../ColumnFilter.vue'
import { useTableFilters } from '../../composables/useTableFilters'
import { useAction } from '../../composables/useAction'
import type { Resident } from '../../types/api'

const { busy, run } = useAction()
const residents = ref<Resident[]>([])
const dialog = ref(false)
const editing = ref<Resident | null>(null)
const form = ref({ name: '', statementName: '' })

onMounted(async () => {
  residents.value = (await run(residentsApi.list)) ?? []
})

function edit(resident: Resident | null) {
  editing.value = resident
  form.value = { name: resident?.name ?? '', statementName: resident?.statementName ?? '' }
  dialog.value = true
}

async function save() {
  const name = form.value.name.trim()
  const statementName = form.value.statementName.trim() || null
  if (!name) return

  const saved = await run(async () => {
    if (editing.value) return residentsApi.update(editing.value.id, name, statementName)
    const created = await residentsApi.create(name)
    return statementName ? residentsApi.update(created.id, name, statementName) : created
  }, 'Morador salvo')

  if (saved) {
    residents.value = [...residents.value.filter((r) => r.id !== saved.id), saved].sort((a, b) => a.name.localeCompare(b.name))
    dialog.value = false
  }
}

async function toggleActive(resident: Resident) {
  const saved = await run(() => (resident.isActive ? residentsApi.deactivate(resident.id) : residentsApi.reactivate(resident.id)))
  if (saved) residents.value = residents.value.map((r) => (r.id === saved.id ? saved : r))
}

const filters = useTableFilters('name', '_statement', '_status')
const rows = computed(() =>
  residents.value.map((r) => ({ ...r, _statement: r.statementName ?? 'igual ao nome', _status: r.isActive ? 'Mora na rep' : 'Saiu' })),
)

</script>

<template>
  <div class="panel-header">
    <p>Quem saiu da rep fica no histórico; só não entra nos próximos meses.</p>
    <Button label="Novo morador" icon="pi pi-plus" @click="edit(null)" />
  </div>

  <DataTable :value="rows" data-key="id" size="small" v-model:filters="filters" filter-display="row">
    <template #empty>Nenhum morador cadastrado.</template>
    <Column field="name" header="Nome" sortable filter-field="name" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
    <Column header="Nome no extrato" filter-field="_statement" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">
        <span v-if="data.statementName">{{ data.statementName }}</span>
        <span v-else class="muted">igual ao nome</span>
      </template>
    </Column>
    <Column header="Situação" filter-field="_status" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">
        <Tag :value="data.isActive ? 'Mora na rep' : 'Saiu'" :severity="data.isActive ? 'success' : 'secondary'" />
      </template>
    </Column>
    <Column header-style="width: 14rem">
      <template #body="{ data }">
        <span class="actions">
          <Button label="Editar" size="small" text @click="edit(data)" />
          <Button :label="data.isActive ? 'Saiu da rep' : 'Voltou'" size="small" text severity="secondary" @click="toggleActive(data)" />
        </span>
      </template>
    </Column>
  </DataTable>

  <Dialog v-model:visible="dialog" modal :header="editing ? `Editar ${editing.name}` : 'Novo morador'" :style="{ width: '28rem' }">
    <form class="form-grid" @submit.prevent="save">
      <div class="field">
        <label for="resident-name">Nome ou apelido</label>
        <InputText id="resident-name" v-model="form.name" autofocus />
      </div>
      <div class="field">
        <label for="resident-statement">Nome no extrato</label>
        <InputText id="resident-statement" v-model="form.statementName" placeholder="Opcional" />
        <small>Como o banco mostra o Pix dessa pessoa, para reconhecer o pagamento. Ex.: MARIA S OLIVEIRA.</small>
      </div>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="dialog = false" />
      <Button label="Salvar" :loading="busy" :disabled="!form.name.trim()" @click="save" />
    </template>
  </Dialog>
</template>
