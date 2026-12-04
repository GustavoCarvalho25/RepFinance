<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import { errorMessage } from '../api/http'
import { useSession } from '../stores/session'

const session = useSession()
const router = useRouter()

const form = ref({ name: '', email: '', password: '' })
const error = ref<string | null>(null)
const waiting = ref(false)
const busy = ref(false)

async function submit() {
  const { name, email, password } = form.value
  if (!name.trim() || !email || !password) return
  busy.value = true
  error.value = null
  try {
    const result = await session.register(name.trim(), email, password)
    if (result.status === 'Active') {
      // The very first account of the platform is let in right away
      await session.login(email, password)
      await router.replace('/')
    } else {
      waiting.value = true
    }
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

      <template v-if="waiting">
        <h1>Cadastro enviado</h1>
        <p class="muted">
          Assim que seu acesso for liberado, você já consegue entrar com {{ form.email }} e criar a sua casa.
        </p>
        <RouterLink :to="{ name: 'login' }" class="auth-switch">Voltar para entrar</RouterLink>
      </template>

      <template v-else>
        <h1>Criar conta</h1>
        <p class="muted">Para quem cuida das contas da casa. Os moradores entram depois, por convite.</p>

        <form class="form-grid" @submit.prevent="submit">
          <div class="field">
            <label for="name">Seu nome</label>
            <InputText id="name" v-model="form.name" autocomplete="name" autofocus fluid />
          </div>
          <div class="field">
            <label for="email">E-mail</label>
            <InputText id="email" v-model="form.email" type="email" autocomplete="email" fluid />
          </div>
          <div class="field">
            <label for="password">Senha</label>
            <Password v-model="form.password" input-id="password" toggle-mask autocomplete="new-password" fluid
              prompt-label="Pelo menos 8 caracteres" weak-label="Fraca" medium-label="Média" strong-label="Forte" />
          </div>
          <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
          <Button type="submit" label="Criar conta" :loading="busy" :disabled="!form.name || !form.email || form.password.length < 8" fluid />
        </form>

        <p class="auth-switch">Já tem conta? <RouterLink :to="{ name: 'login' }">Entrar</RouterLink></p>
      </template>
    </section>
  </main>
</template>
