<script setup lang="ts">
import { ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import InputNumber from 'primevue/inputnumber'
import Checkbox from 'primevue/checkbox'
import { billingPeriodsApi } from '../api/billingPeriods'
import { useAction } from '../composables/useAction'
import type { BillingPeriod, PendingExpense } from '../types/api'
import { categoryLabels } from '../utils/format'

const props = defineProps<{ month: string; bill: PendingExpense | null }>()
const visible = defineModel<boolean>('visible', { required: true })
const emit = defineEmits<{ saved: [period: BillingPeriod] }>()

const { busy, run } = useAction()
const amount = ref<number | null>(null)
const saveAsDefault = ref(false)

watch(visible, (isVisible) => {
  if (isVisible) {
    amount.value = null
    saveAsDefault.value = false
  }
})

async function save() {
  if (!props.bill || !amount.value) return
  const bill = props.bill
  const period = await run(
    () => billingPeriodsApi.fillPending(props.month, bill.recurringExpenseId, amount.value ?? 0, saveAsDefault.value),
    `${bill.description} preenchida`,
  )
  if (period) {
    visible.value = false
    emit('saved', period)
  }
}
</script>

<template>
  <Dialog v-model:visible="visible" modal :header="bill ? `Valor de ${bill.description}` : 'Valor da conta'" :style="{ width: '26rem' }">
    <form v-if="bill" class="form-grid" @submit.prevent="save">
      <p class="muted">{{ categoryLabels[bill.category] }}: digite o valor da conta deste mês.</p>
      <div class="field">
        <label for="pending-amount">Valor</label>
        <InputNumber
          v-model="amount"
          input-id="pending-amount"
          mode="currency"
          currency="BRL"
          locale="pt-BR"
          :min="0.01"
          autofocus
        />
      </div>
      <div class="check">
        <Checkbox v-model="saveAsDefault" input-id="save-default" binary />
        <label for="save-default">
          Usar este valor nos próximos meses
          <small>Bom para contas que não mudam, como uma assinatura. Deixe desmarcado para luz e água.</small>
        </label>
      </div>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="visible = false" />
      <Button label="Salvar valor" :loading="busy" :disabled="!amount" @click="save" />
    </template>
  </Dialog>
</template>
