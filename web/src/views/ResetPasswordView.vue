<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import Button from 'primevue/button'
import Password from 'primevue/password'
import Message from 'primevue/message'
import { errorMessage, http } from '../api/http'

/** Opened from the link (e-mail or sent by the admin): ?email=…&token=… */
const route = useRoute()
const email = String(route.query.email ?? '')
const token = String(route.query.token ?? '')

const password = ref('')
const done = ref(false)
const error = ref<string | null>(null)
const busy = ref(false)

async function save() {
  busy.value = true
  error.value = null
  try {
    await http.post('/api/auth/reset-password', { email, token, password: password.value })
    done.value = true
  } catch (e) {
    error.value = errorMessage(e)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <main class="auth-page">
    <section class="auth-card">
      <div class="auth-brand">
        <span class="brand-mark" aria-hidden="true">R</span>
        <span>RepFin</span>
      </div>

      <Message v-if="!email || !token" severity="warn" :closable="false">Link incompleto. Abra de novo o link que você recebeu.</Message>

      <template v-else-if="done">
        <h1>Senha nova salva</h1>
        <p class="muted">Agora é só entrar com {{ email }} e a senha nova.</p>
        <RouterLink :to="{ name: 'login' }" class="auth-switch">Entrar</RouterLink>
      </template>

      <template v-else>
        <h1>Criar nova senha</h1>
        <p class="muted">Para a conta {{ email }}.</p>
        <form class="form-grid" @submit.prevent="save">
          <div class="field">
            <label for="password">Senha nova</label>
            <Password v-model="password" input-id="password" toggle-mask autocomplete="new-password" fluid
              prompt-label="Pelo menos 8 caracteres" weak-label="Fraca" medium-label="Média" strong-label="Forte" />
          </div>
          <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
          <Button type="submit" label="Salvar senha" :loading="busy" :disabled="password.length < 8" fluid />
        </form>
      </template>
    </section>
  </main>
</template>
