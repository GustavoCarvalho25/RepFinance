<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Dialog from 'primevue/dialog'
import Button from 'primevue/button'
import Select from 'primevue/select'
import { exportApi } from '../api/history'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import { formatMonth } from '../utils/format'

/** Picks a range of months and downloads them as three history sheets, ready to copy into a spreadsheet. */
const props = defineProps<{ month?: string }>()
const visible = defineModel<boolean>('visible', { required: true })

const { busy, run } = useAction()
const { months, load } = useMonths()
const from = ref<string | null>(null)
const to = ref<string | null>(null)

const options = computed(() => months.value.map((m) => ({ label: formatMonth(m.referenceMonth), value: m.referenceMonth })))

watch(visible, async (isVisible) => {
  if (!isVisible) return
  if (!months.value.length) await load()
  // Default: the given month, or the latest one that is not open anymore
  const fallback = months.value.find((m) => m.status !== 'Open')?.referenceMonth ?? months.value[0]?.referenceMonth ?? null
  from.value = props.month ?? fallback
  to.value = props.month ?? fallback
})

async function download() {
  if (!from.value || !to.value) return
  const ok = await run(() => exportApi.spreadsheet(from.value!, to.value!).then(() => true), 'Planilha baixada')
  if (ok) visible.value = false
}
</script>

<template>
  <Dialog v-model:visible="visible" modal header="Exportar para a planilha" :style="{ width: '30rem' }">
    <div class="form-grid">
      <p class="muted">Baixa um arquivo de Excel com o histórico dos meses escolhidos, em três abas fáceis de copiar:</p>
      <ul class="tabs-list muted">
        <li><strong>Fluxo de Caixa:</strong> um bloco "GASTOS mês" por mês, com data, quem, o quê, valor e se já foi acertado.</li>
        <li><strong>Contas do Mês:</strong> uma linha por mês, com o total de cada categoria, o gasto total, o arrecadado e a sobra (estes dois com o mês fechado).</li>
        <li><strong>Controle de Pagamentos:</strong> cada morador numa linha e cada mês numa coluna, com a parte de cada um (sem caixinha).</li>
      </ul>
      <div class="range">
        <div class="field">
          <label for="export-from">De</label>
          <Select v-model="from" input-id="export-from" :options="options" option-label="label" option-value="value" />
        </div>
        <div class="field">
          <label for="export-to">Até</label>
          <Select v-model="to" input-id="export-to" :options="options" option-label="label" option-value="value" />
        </div>
      </div>
    </div>
    <template #footer>
      <Button label="Cancelar" text @click="visible = false" />
      <Button label="Baixar planilha" icon="pi pi-download" :loading="busy" :disabled="!from || !to" @click="download" />
    </template>
  </Dialog>
</template>

<style scoped>
.tabs-list {
  margin: 0;
  padding-left: 1.1rem;
  font-size: 0.9rem;
  display: grid;
  gap: 0.35rem;
}

.range {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 0.75rem;
}
</style>
