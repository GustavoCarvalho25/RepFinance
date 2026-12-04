<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import { useNotifications } from '../stores/notifications'

const props = defineProps<{ month: string }>()
const emit = defineEmits<{ close: [] }>()

const { busy, run } = useAction()
const notifications = useNotifications()
const message = ref('')

onMounted(async () => {
  message.value = (await run(() => billingPeriodsApi.whatsAppMessage(props.month))) ?? ''
})

async function copy() {
  try {
    await navigator.clipboard.writeText(message.value)
    notifications.success('Mensagem copiada: é só colar no grupo')
  } catch {
    notifications.error('Não foi possível copiar. Selecione o texto e copie manualmente.')
  }
}
</script>

<template>
  <div class="overlay" @click.self="emit('close')">
    <div class="dialog" role="dialog" aria-modal="true" aria-labelledby="whatsapp-title">
      <header class="card-header">
        <h2 id="whatsapp-title">Mensagem para o grupo</h2>
        <button type="button" class="link" aria-label="Fechar" @click="emit('close')">×</button>
      </header>
      <p v-if="busy" class="muted">Carregando…</p>
      <textarea v-else v-model="message" rows="18" readonly></textarea>
      <footer class="dialog-actions">
        <button type="button" @click="emit('close')">Fechar</button>
        <button type="button" class="primary" :disabled="!message" @click="copy">Copiar mensagem</button>
      </footer>
    </div>
  </div>
</template>
