<script setup lang="ts">
import { computed, ref } from 'vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import type { BillingPeriod, Resident, Room } from '../types/api'

const props = defineProps<{ period: BillingPeriod; residents: Resident[]; rooms: Room[] }>()
const emit = defineEmits<{ updated: [period: BillingPeriod] }>()

const { busy, run } = useAction()
const residentId = ref('')
const roomId = ref('')

const editable = computed(() => props.period.status === 'Open')

const availableResidents = computed(() =>
  props.residents.filter((r) => r.isActive && !props.period.occupancies.some((o) => o.residentId === r.id)),
)

const roomsWithPeople = computed(() =>
  props.rooms.map((room) => ({
    room,
    people: props.period.occupancies.filter((o) => o.roomId === room.id),
  })),
)

async function assign() {
  if (!residentId.value || !roomId.value) return
  const updated = await run(
    () => billingPeriodsApi.assignResident(props.period.referenceMonth, residentId.value, roomId.value),
    'Morador adicionado ao quarto',
  )
  if (updated) {
    emit('updated', updated)
    residentId.value = ''
  }
}

async function unassign(id: string) {
  const updated = await run(() => billingPeriodsApi.unassignResident(props.period.referenceMonth, id), 'Morador removido do mês')
  if (updated) emit('updated', updated)
}
</script>

<template>
  <section class="card">
    <header class="card-header">
      <h2>Quem mora onde</h2>
      <span class="hint">{{ period.occupancies.length }} moradores neste mês</span>
    </header>

    <form v-if="editable" class="inline-form" @submit.prevent="assign">
      <select v-model="residentId" required aria-label="Morador">
        <option value="" disabled>Morador…</option>
        <option v-for="r in availableResidents" :key="r.id" :value="r.id">{{ r.name }}</option>
      </select>
      <select v-model="roomId" required aria-label="Quarto">
        <option value="" disabled>Quarto…</option>
        <option v-for="r in rooms" :key="r.id" :value="r.id">{{ r.name }} (nota {{ r.score.toFixed(2) }})</option>
      </select>
      <button type="submit" class="primary" :disabled="busy">Adicionar</button>
    </form>

    <ul class="rooms-list">
      <li v-for="{ room, people } in roomsWithPeople" :key="room.id">
        <div class="room-title">
          <strong>{{ room.name }}</strong>
          <span class="muted">{{ people.length }}/{{ room.capacity }}</span>
        </div>
        <div class="chips">
          <span v-for="o in people" :key="o.residentId" class="chip">
            {{ o.residentName }}
            <button
              v-if="editable"
              type="button"
              class="chip-remove"
              :disabled="busy"
              :aria-label="`Remover ${o.residentName}`"
              @click="unassign(o.residentId)"
            >×</button>
          </span>
          <span v-if="people.length === 0" class="muted">vazio</span>
        </div>
      </li>
    </ul>
  </section>
</template>
