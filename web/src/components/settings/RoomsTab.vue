<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import { roomsApi } from '../../api/settings'
import ColumnFilter from '../ColumnFilter.vue'
import { useTableFilters } from '../../composables/useTableFilters'
import { useAction } from '../../composables/useAction'
import type { Room } from '../../types/api'

const { busy, run } = useAction()
const rooms = ref<Room[]>([])
const dialog = ref(false)
const editing = ref<Room | null>(null)
const form = ref<{ name: string; score: number | null; capacity: number | null }>({ name: '', score: null, capacity: 1 })

onMounted(async () => {
  rooms.value = (await run(roomsApi.list)) ?? []
})

function edit(room: Room | null) {
  editing.value = room
  form.value = { name: room?.name ?? '', score: room?.score ?? null, capacity: room?.capacity ?? 1 }
  dialog.value = true
}

async function save() {
  const { name, score, capacity } = form.value
  if (!name.trim() || score === null || !capacity) return
  const input = { name: name.trim(), score, capacity }
  const saved = await run(() => (editing.value ? roomsApi.update(editing.value.id, input) : roomsApi.create(input)), 'Quarto salvo')
  if (saved) {
    rooms.value = [...rooms.value.filter((r) => r.id !== saved.id), saved].sort((a, b) => a.name.localeCompare(b.name))
    dialog.value = false
  }
}

const filters = useTableFilters('name', '_score', '_capacity')
const rows = computed(() => rooms.value.map((r) => ({ ...r, _score: String(r.score).replace('.', ','), _capacity: String(r.capacity) })))

</script>

<template>
  <div class="panel-header">
    <p>A nota (0 a 10) define quanto do aluguel o quarto paga: quarto com nota maior paga mais. Mudar a nota vale a partir do próximo mês aberto.</p>
    <Button label="Novo quarto" icon="pi pi-plus" @click="edit(null)" />
  </div>

  <DataTable :value="rows" data-key="id" size="small" v-model:filters="filters" filter-display="row">
    <template #empty>Nenhum quarto cadastrado.</template>
    <Column field="name" header="Quarto" sortable filter-field="name" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
    <Column field="score" header="Nota" class="col-money" sortable filter-field="_score" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
    <Column field="capacity" header="Vagas" class="col-money" filter-field="_capacity" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
    <Column header-style="width: 7rem">
      <template #body="{ data }">
        <Button label="Editar" size="small" text @click="edit(data)" />
      </template>
    </Column>
  </DataTable>

  <Dialog v-model:visible="dialog" modal :header="editing ? `Editar ${editing.name}` : 'Novo quarto'" :style="{ width: '26rem' }">
    <form class="form-grid" @submit.prevent="save">
      <div class="field">
        <label for="room-name">Nome</label>
        <InputText id="room-name" v-model="form.name" autofocus />
      </div>
      <div class="field">
        <label for="room-score">Nota</label>
        <InputNumber v-model="form.score" input-id="room-score" :min="0" :max="10" :max-fraction-digits="2" locale="pt-BR" />
      </div>
      <div class="field">
        <label for="room-capacity">Vagas</label>
        <InputNumber v-model="form.capacity" input-id="room-capacity" :min="1" :max="10" show-buttons />
      </div>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="dialog = false" />
      <Button label="Salvar" :loading="busy" @click="save" />
    </template>
  </Dialog>
</template>
