<script setup lang="ts">
import AuthShell from '../components/brand/AuthShell.vue'
import { onMounted, onUnmounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Password from 'primevue/password'
import Message from 'primevue/message'
import SelectButton from 'primevue/selectbutton'
import { errorMessage } from '../api/http'
import { invitesApi, type InviteInfo } from '../api/portal'
import { useSession } from '../stores/session'
import { applyBranding } from '../utils/branding'

/** A resident opens the link the treasurer sent: creates an account (or uses theirs) and lands in the portal. */
const props = defineProps<{ token: string }>()
const session = useSession()
const router = useRouter()

const info = ref<InviteInfo | null>(null)
const loadError = ref<string | null>(null)
const mode = ref<'new' | 'existing'>('new')
const form = ref({ name: '', email: '', password: '' })
const error = ref<string | null>(null)
const busy = ref(false)

onMounted(async () => {
  try {
    info.value = await invitesApi.info(props.token)
    form.value.name = info.value.residentName ?? ''
    // The invite opens in the house's colours (buttons included); leaving it brings Divo's back
    applyBranding(info.value.primaryColor, info.value.sidebarColor)
  } catch (e) {
    loadError.value = errorMessage(e)
  }
})

onUnmounted(() => applyBranding())

async function accept() {
  busy.value = true
  error.value = null
  try {
    const { houseId } = await invitesApi.accept(props.token, form.value.email, form.value.password, mode.value === 'new' ? form.value.name : null)
    await session.load()
    await router.replace({ name: 'portal', params: { houseId } })
  } catch (e) {
    error.value = errorMessage(e)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <AuthShell :house="info ? { name: info.houseName, primaryColor: info.primaryColor, sidebarColor: info.sidebarColor } : null">
    <section class="auth-card">

      <Message v-if="loadError" severity="error" :closable="false">{{ loadError }}</Message>

      <template v-else-if="info && !info.usable">
        <h1>Convite expirado</h1>
        <p class="muted">Este link já foi usado ou passou de 7 dias. Peça um novo para quem cuida das contas da {{ info.houseName }}.</p>
      </template>

      <template v-else-if="info">
        <h1>{{ info.houseName }}</h1>
        <p v-if="info.residentName" class="muted">
          Você foi convidado como <strong>{{ info.residentName }}</strong>. Com a conta, você vê quanto deve no mês e lança o que
          comprou para a casa.
        </p>
        <p v-else class="muted">
          Você foi convidado para a casa. Depois de entrar, quem cuida das contas liga a sua conta ao seu cadastro de morador; até lá,
          você só vê um aviso de espera.
        </p>

        <SelectButton
          v-model="mode"
          :options="[
            { label: 'Criar conta', value: 'new' },
            { label: 'Já tenho conta', value: 'existing' },
          ]"
          option-label="label"
          option-value="value"
          :allow-empty="false"
          aria-label="Tipo de acesso"
        />

        <form class="form-grid" @submit.prevent="accept">
          <div v-if="mode === 'new'" class="field">
            <label for="name">Seu nome</label>
            <InputText id="name" v-model="form.name" autocomplete="name" fluid />
          </div>
          <div class="field">
            <label for="email">E-mail</label>
            <InputText id="email" v-model="form.email" type="email" autocomplete="email" fluid />
          </div>
          <div class="field">
            <label for="password">Senha</label>
            <Password v-model="form.password" input-id="password" :feedback="mode === 'new'" toggle-mask
              :autocomplete="mode === 'new' ? 'new-password' : 'current-password'" fluid
              prompt-label="Pelo menos 8 caracteres" weak-label="Fraca" medium-label="Média" strong-label="Forte" />
          </div>
          <Message v-if="error" severity="error" :closable="false">{{ error }}</Message>
          <Button type="submit" :label="mode === 'new' ? 'Criar conta e entrar' : 'Entrar na casa'" :loading="busy"
            :disabled="!form.email || form.password.length < 8 || (mode === 'new' && !form.name.trim())" fluid />
        </form>
      </template>
    </section>
  </AuthShell>
</template>
