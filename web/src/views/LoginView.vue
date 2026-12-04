<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import { errorMessage } from '../api/http'
import { useSession } from '../stores/session'

const session = useSession()
const route = useRoute()
const router = useRouter()

const email = ref('')
const password = ref('')
const error = ref<string | null>(null)
const busy = ref(false)

async function submit() {
  if (!email.value || !password.value) return
  busy.value = true
  error.value = null
  try {
    await session.login(email.value, password.value)
    const redirect = typeof route.query.redirect === 'string' && route.query.redirect.startsWith('/') ? route.query.redirect : '/'
    await router.replace(redirect)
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
      <h1>Entrar</h1>
      <p class="muted">As contas da casa, divididas sem planilha.</p>

      <form class="form-grid" @submit.prevent="submit">
        <div class="field">
          <label for="email">E-mail</label>
          <InputText id="email" v-model="email" type="email" autocomplete="email" autofocus fluid />
        </div>
        <div class="field">
          <label for="password">Senha</label>
          <Password v-model="password" input-id="password" :feedback="false" toggle-mask autocomplete="current-password" fluid />
          <RouterLink :to="{ name: 'forgot-password' }" class="forgot">Esqueci a senha</RouterLink>
        </div>
        <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
        <Button type="submit" label="Entrar" :loading="busy" :disabled="!email || !password" fluid />
      </form>

      <p class="auth-switch">Ainda não tem conta? <RouterLink :to="{ name: 'register' }">Criar conta</RouterLink></p>
    </section>
  </main>
</template>

<style scoped>
.forgot {
  align-self: flex-end;
  font-size: 0.88rem;
}
</style>
