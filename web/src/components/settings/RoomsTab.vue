<script setup lang="ts">
import { onMounted, ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import { roomsApi } from '../../api/settings'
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
</script>

<template>
  <div class="panel-header">
    <p>A nota (0 a 10) define quanto do aluguel o quarto paga: quarto com nota maior paga mais. Mudar a nota vale a partir do próximo mês aberto.</p>
    <Button label="Novo quarto" icon="pi pi-plus" @click="edit(null)" />
  </div>

  <DataTable :value="rooms" data-key="id" size="small">
    <template #empty>Nenhum quarto cadastrado.</template>
    <Column field="name" header="Quarto" sortable />
    <Column field="score" header="Nota" class="col-money" sortable />
    <Column field="capacity" header="Vagas" class="col-money" />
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
