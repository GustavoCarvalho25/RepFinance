<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Tag from 'primevue/tag'
import { useAction } from '../composables/useAction'
import { useSession } from '../stores/session'
import type { House } from '../types/api'

/** Every house the person can open, and creating a new one. */
const session = useSession()
const router = useRouter()
const { busy, run } = useAction()

const name = ref('')
const mine = computed(() => session.houses.filter((h) => h.role !== null))
const others = computed(() => session.houses.filter((h) => h.role === null))

function open(house: House) {
  router.push({ name: house.role === 'Resident' || house.role === 'Guest' ? 'portal' : 'dashboard', params: { houseId: house.id } })
}

async function create() {
  if (!name.value.trim()) return
  const house = await run(() => session.createHouse(name.value.trim()), 'Casa criada')
  if (house) {
    name.value = ''
    router.push({ name: 'settings', params: { houseId: house.id } })
  }
}

async function logout() {
  await session.logout()
  router.replace({ name: 'login' })
}
</script>

<template>
  <main class="auth-page">
    <section class="auth-card wide">
      <div class="houses-top">
        <div class="auth-brand">
          <span class="brand-mark" aria-hidden="true">R</span>
          <span>RepFin</span>
        </div>
        <span class="top-actions">
          <Button v-if="session.me?.isPlatformAdmin" label="Admin" icon="pi pi-shield" text size="small" @click="router.push({ name: 'admin' })" />
          <Button :label="`Sair (${session.me?.name ?? ''})`" text size="small" @click="logout" />
        </span>
      </div>

      <h1>{{ mine.length ? 'Suas casas' : 'Crie sua casa' }}</h1>
      <p v-if="!mine.length" class="muted">Uma casa é uma república, uma casa dividida ou um imóvel que você aluga por quarto.</p>

      <ul v-if="mine.length" class="house-list">
        <li v-for="house in mine" :key="house.id">
          <button type="button" class="house-item" @click="open(house)">
            <span class="house-initial" aria-hidden="true">{{ house.name.charAt(0).toUpperCase() }}</span>
            <span class="house-name">{{ house.name }}</span>
            <Tag :value="house.role === 'Treasurer' ? 'Financeiro' : house.role === 'Guest' ? 'Aguardando vínculo' : 'Morador'" severity="secondary" />
            <i class="pi pi-angle-right muted" aria-hidden="true" />
          </button>
        </li>
      </ul>

      <form class="new-house" @submit.prevent="create">
        <label for="house-name" class="muted">{{ mine.length ? 'Nova casa' : 'Nome da casa' }}</label>
        <div class="new-house-row">
          <InputText id="house-name" v-model="name" placeholder="Ex.: República Vai Da Nada" fluid />
          <Button type="submit" label="Criar" icon="pi pi-plus" :loading="busy" :disabled="!name.trim()" />
        </div>
      </form>

      <template v-if="others.length">
        <h2 class="others-title">Outras casas da plataforma</h2>
        <p class="muted">Você vê estas casas porque é admin da plataforma. Entrar nelas fica registrado.</p>
        <ul class="house-list">
          <li v-for="house in others" :key="house.id">
            <button type="button" class="house-item" @click="open(house)">
              <span class="house-initial" aria-hidden="true">{{ house.name.charAt(0).toUpperCase() }}</span>
              <span class="house-name">{{ house.name }}</span>
              <span class="muted">{{ house.memberCount }} pessoa(s)</span>
              <i class="pi pi-angle-right muted" aria-hidden="true" />
            </button>
          </li>
        </ul>
      </template>
    </section>
  </main>
</template>

<style scoped>
.houses-top {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.house-list {
  list-style: none;
  margin: 1.25rem 0 0;
  padding: 0;
  display: grid;
  gap: 0.5rem;
}

.house-item {
  display: flex;
  align-items: center;
  gap: 0.85rem;
  width: 100%;
  padding: 0.75rem 0.9rem;
  border: 1px solid var(--line);
  border-radius: var(--radius-control);
  background: var(--surface);
  font: inherit;
  color: inherit;
  text-align: left;
  cursor: pointer;
}

.house-item:hover {
  border-color: var(--jabuticaba);
  background: var(--jabuticaba-soft);
}

.house-initial {
  display: grid;
  place-items: center;
  width: 2.2rem;
  height: 2.2rem;
  border-radius: 50% 50% 50% 8px;
  background: var(--jabuticaba);
  color: #fff;
  font-family: var(--font-display);
  font-weight: 700;
}

.house-name {
  flex: 1;
  font-weight: 600;
}

.new-house {
  display: grid;
  gap: 0.35rem;
  margin-top: 1.5rem;
}

.new-house-row {
  display: flex;
  gap: 0.5rem;
}

.others-title {
  margin-top: 2rem;
  font-size: 1.05rem;
}
</style>
