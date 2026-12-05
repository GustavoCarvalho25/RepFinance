<script setup lang="ts">
import { ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Textarea from 'primevue/textarea'
import { useRouter } from 'vue-router'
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
const router = useRouter()

/** Residents open their own page from the group: amounts, details and the Pix QR Code are there. */
function portalLink() {
  const path = router.resolve({ name: 'portal', params: { houseId: session.houseId ?? '' } }).href
  return new URL(path, window.location.origin).toString()
}

async function load() {
  message.value = ''
  message.value = (await run(() => billingPeriodsApi.whatsAppMessage(props.month, portalLink()))) ?? ''
}

watch(visible, (isVisible) => {
  if (isVisible) load()
})

async function copy() {
  await navigator.clipboard.writeText(message.value)
  toast.add({ severity: 'success', summary: 'Mensagem copiada', life: 2500 })
}
</script>

<template>
  <Dialog v-model:visible="visible" modal header="Mensagem para o grupo" :style="{ width: '34rem' }">
    <Textarea v-model="message" rows="16" class="message" :disabled="busy" aria-label="Mensagem" />
    <template #footer>
      <Button label="Fechar" text @click="visible = false" />
      <Button label="Copiar mensagem" icon="pi pi-copy" :disabled="!message" @click="copy" />
    </template>
  </Dialog>
</template>

<style scoped>
.message {
  width: 100%;
  font-family: var(--font-body);
  font-variant-numeric: tabular-nums;
}
</style>
