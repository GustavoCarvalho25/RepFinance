<script setup lang="ts">
import { ref, watch } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import { useAction } from '../../composables/useAction'
import { useSession } from '../../stores/session'

/** The house itself: its name (logo and colours come in the visual identity stage). */
const session = useSession()
const { busy, run } = useAction()
const name = ref(session.house?.name ?? '')

watch(() => session.house?.name, (value) => (name.value = value ?? ''))

async function save() {
  const id = session.houseId
  if (!id || !name.value.trim()) return
  await run(() => session.renameHouse(id, name.value.trim()), 'Nome salvo')
}
</script>

<template>
  <form class="form-grid house-form" @submit.prevent="save">
    <div class="field">
      <label for="house-name">Nome da casa</label>
      <InputText id="house-name" v-model="name" fluid />
      <small>Aparece no menu, no título da página e para quem você convidar.</small>
    </div>
    <div>
      <Button type="submit" label="Salvar nome" :loading="busy" :disabled="!name.trim() || name.trim() === session.house?.name" />
    </div>
  </form>
</template>

<style scoped>
.house-form {
  max-width: 30rem;
  padding: 0.5rem 0;
}
</style>
