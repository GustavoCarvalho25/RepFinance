<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { residentsApi } from '../api/residents'
import { useAction } from '../composables/useAction'
import type { Resident } from '../types/api'

const { busy, run } = useAction()
const residents = ref<Resident[]>([])
const newName = ref('')
const showInactive = ref(false)
const editingId = ref<string | null>(null)
const editingName = ref('')

const visible = computed(() => residents.value.filter((r) => showInactive.value || r.isActive))

async function load() {
  residents.value = (await run(() => residentsApi.list())) ?? residents.value
}

function replace(updated: Resident) {
  residents.value = residents.value.map((r) => (r.id === updated.id ? updated : r))
}

async function create() {
  const created = await run(() => residentsApi.create(newName.value), `${newName.value.trim()} cadastrado`)
  if (created) {
    residents.value = [...residents.value, created].sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'))
    newName.value = ''
  }
}

function startEditing(resident: Resident) {
  editingId.value = resident.id
  editingName.value = resident.name
}

async function saveName(id: string) {
  const updated = await run(() => residentsApi.rename(id, editingName.value), 'Nome atualizado')
  if (updated) {
    replace(updated)
    editingId.value = null
  }
}

async function toggleActive(resident: Resident) {
  const updated = await run(
    () => (resident.isActive ? residentsApi.deactivate(resident.id) : residentsApi.reactivate(resident.id)),
    resident.isActive ? `${resident.name} marcado como ex-morador` : `${resident.name} reativado`,
  )
  if (updated) replace(updated)
}

onMounted(load)
</script>

<template>
  <h1>Moradores</h1>

  <section class="card">
    <form class="inline-form" @submit.prevent="create">
      <input v-model="newName" type="text" placeholder="Nome ou apelido" required aria-label="Nome" />
      <button type="submit" class="primary" :disabled="busy">Cadastrar</button>
      <label class="checkbox push-right">
        <input v-model="showInactive" type="checkbox" />
        Mostrar ex-moradores
      </label>
    </form>
  </section>

  <section class="card">
    <p v-if="visible.length === 0" class="empty">Nenhum morador cadastrado.</p>
    <ul v-else class="simple-list">
      <li v-for="r in visible" :key="r.id" :class="{ inactive: !r.isActive }">
        <form v-if="editingId === r.id" class="inline-form" @submit.prevent="saveName(r.id)">
          <input v-model="editingName" type="text" required aria-label="Novo nome" />
          <button type="submit" class="primary" :disabled="busy">Salvar</button>
          <button type="button" @click="editingId = null">Cancelar</button>
        </form>
        <template v-else>
          <span>
            {{ r.name }}
            <span v-if="!r.isActive" class="badge badge-closed">ex-morador</span>
          </span>
          <span class="actions">
            <button type="button" class="link" @click="startEditing(r)">Renomear</button>
            <button type="button" class="link" :class="{ danger: r.isActive }" :disabled="busy" @click="toggleActive(r)">
              {{ r.isActive ? 'Saiu da casa' : 'Reativar' }}
            </button>
          </span>
        </template>
      </li>
    </ul>
  </section>
</template>
