<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { errorMessage, http } from '../api/http'

const email = ref('')
const sent = ref(false)
const error = ref<string | null>(null)
const busy = ref(false)

async function send() {
  if (!email.value) return
  busy.value = true
  error.value = null
  try {
    await http.post('/api/auth/forgot-password', { email: email.value })
    sent.value = true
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

      <template v-if="sent">
        <h1>Confira seu e-mail</h1>
        <p class="muted">
          Se existir uma conta com {{ email }}, enviamos um link para criar uma nova senha. Ele vale por 2 horas. Não chegou? Veja o
          spam, ou peça o link para o admin da plataforma.
        </p>
      </template>

      <template v-else>
        <h1>Esqueci a senha</h1>
        <p class="muted">Informe o e-mail da sua conta: mandamos um link para você criar uma senha nova.</p>
        <form class="form-grid" @submit.prevent="send">
          <div class="field">
            <label for="email">E-mail</label>
            <InputText id="email" v-model="email" type="email" autocomplete="email" autofocus fluid />
          </div>
          <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
          <Button type="submit" label="Enviar link" :loading="busy" :disabled="!email" fluid />
        </form>
      </template>

      <p class="auth-switch"><RouterLink :to="{ name: 'login' }">Voltar para entrar</RouterLink></p>
    </section>
  </main>
</template>
