<script setup lang="ts">
import { ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import { useSession } from '../stores/session'
import { useToast } from 'primevue/usetoast'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'

const props = defineProps<{ month: string }>()
const visible = defineModel<boolean>('visible', { required: true })

const { busy, run } = useAction()
const toast = useToast()
const message = ref('')
const session = useSession()
const includePix = ref(false)

async function load() {
  message.value = ''
  message.value = (await run(() => billingPeriodsApi.whatsAppMessage(props.month, includePix.value))) ?? ''
}

watch(visible, (isVisible) => {
  if (isVisible) load()
})
watch(includePix, load)

async function copy() {
  await navigator.clipboard.writeText(message.value)
  toast.add({ severity: 'success', summary: 'Mensagem copiada', life: 2500 })
}
</script>

<template>
  <Dialog v-model:visible="visible" modal header="Mensagem para o grupo" :style="{ width: '34rem' }">
    <label v-if="session.house?.pixKey" class="pix-toggle">
      <Checkbox v-model="includePix" binary />
      Incluir o Pix copia e cola de cada um, com o valor exato
    </label>
    <Textarea v-model="message" rows="16" class="message" :disabled="busy" aria-label="Mensagem" />
    <template #footer>
      <Button label="Fechar" text @click="visible = false" />
      <Button label="Copiar mensagem" icon="pi pi-copy" :disabled="!message" @click="copy" />
    </template>
  </Dialog>
</template>

<style scoped>
.pix-toggle {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  margin-bottom: 0.75rem;
  font-size: 0.93rem;
  cursor: pointer;
}

.message {
  width: 100%;
  font-family: var(--font-body);
  font-variant-numeric: tabular-nums;
}
</style>
