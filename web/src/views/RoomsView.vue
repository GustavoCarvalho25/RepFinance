<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { roomsApi } from '../api/rooms'
import type { RoomInput } from '../api/rooms'
import { useAction } from '../composables/useAction'
import { useNotifications } from '../stores/notifications'
import type { Room } from '../types/api'
import { parseAmount } from '../utils/format'

interface RoomForm {
  name: string
  score: string
  capacity: string
}

const { busy, run } = useAction()
const notifications = useNotifications()
const rooms = ref<Room[]>([])
const newRoom = reactive<RoomForm>({ name: '', score: '', capacity: '2' })
const editingId = ref<string | null>(null)
const editing = reactive<RoomForm>({ name: '', score: '', capacity: '' })

function toInput(form: RoomForm): RoomInput | null {
  const score = parseAmount(form.score)
  const capacity = Number(form.capacity)
  if (!Number.isFinite(score) || score < 0 || score > 10) {
    notifications.error('A nota precisa estar entre 0 e 10.')
    return null
  }
  if (!Number.isInteger(capacity) || capacity < 1) {
    notifications.error('A capacidade precisa ser um número inteiro maior que zero.')
    return null
  }
  return { name: form.name, score, capacity }
}

async function load() {
  rooms.value = (await run(() => roomsApi.list())) ?? rooms.value
}

async function create() {
  const input = toInput(newRoom)
  if (!input) return
  const created = await run(() => roomsApi.create(input), `${input.name.trim()} cadastrado`)
  if (created) {
    rooms.value = [...rooms.value, created].sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'))
    Object.assign(newRoom, { name: '', score: '', capacity: '2' })
  }
}

function startEditing(room: Room) {
  editingId.value = room.id
  Object.assign(editing, { name: room.name, score: String(room.score), capacity: String(room.capacity) })
}

async function save(id: string) {
  const input = toInput(editing)
  if (!input) return
  const updated = await run(() => roomsApi.update(id, input), 'Quarto atualizado')
  if (updated) {
    rooms.value = rooms.value.map((r) => (r.id === id ? updated : r))
    editingId.value = null
  }
}

onMounted(load)
</script>

<template>
  <h1>Quartos</h1>

  <section class="card">
    <form class="inline-form" @submit.prevent="create">
      <input v-model="newRoom.name" type="text" placeholder="Nome do quarto" required aria-label="Nome" />
      <input v-model="newRoom.score" type="text" inputmode="decimal" placeholder="Nota (0 a 10)" required aria-label="Nota" class="amount" />
      <input v-model="newRoom.capacity" type="number" min="1" placeholder="Vagas" required aria-label="Capacidade" class="amount" />
      <button type="submit" class="primary" :disabled="busy">Cadastrar</button>
    </form>
    <p class="hint">
      A nota define quanto da metade "por quarto" do aluguel cada quarto paga. Alterar a nota só vale para os próximos meses abertos.
    </p>
  </section>

  <section class="card">
    <p v-if="rooms.length === 0" class="empty">Nenhum quarto cadastrado.</p>
    <div v-else class="table-wrapper">
      <table>
        <thead>
          <tr>
            <th>Quarto</th>
            <th class="number">Nota</th>
            <th class="number">Vagas</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in rooms" :key="r.id">
            <template v-if="editingId === r.id">
              <td><input v-model="editing.name" type="text" aria-label="Nome" /></td>
              <td class="number"><input v-model="editing.score" type="text" inputmode="decimal" class="amount" aria-label="Nota" /></td>
              <td class="number"><input v-model="editing.capacity" type="number" min="1" class="amount" aria-label="Vagas" /></td>
              <td class="actions">
                <button type="button" class="primary" :disabled="busy" @click="save(r.id)">Salvar</button>
                <button type="button" @click="editingId = null">Cancelar</button>
              </td>
            </template>
            <template v-else>
              <td>{{ r.name }}</td>
              <td class="number">{{ r.score.toFixed(2) }}</td>
              <td class="number">{{ r.capacity }}</td>
              <td class="actions"><button type="button" class="link" @click="startEditing(r)">Editar</button></td>
            </template>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
