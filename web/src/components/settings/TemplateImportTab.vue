<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import StatementFilePicker from '../StatementFilePicker.vue'
import { templateImportApi, type TemplateImportResult, type TemplatePreview } from '../../api/history'
import { useAction } from '../../composables/useAction'
import { formatCurrency, formatMonth } from '../../utils/format'

/** Download the RepFin template, fill it in, send it back: preview first, then import. */
const { busy, run } = useAction()
const file = ref<File | null>(null)
const preview = ref<TemplatePreview | null>(null)
const result = ref<TemplateImportResult | null>(null)

async function pick(selected: File) {
  file.value = selected
  result.value = null
  preview.value = (await run(() => templateImportApi.preview(selected))) ?? null
}

async function importNow() {
  if (!file.value) return
  result.value = (await run(() => templateImportApi.import(file.value!), 'Histórico importado')) ?? null
  if (result.value) preview.value = null
}
</script>

<template>
  <div class="template-import">
    <ol class="steps">
      <li>
        <strong>Baixe o modelo.</strong> É um Excel com uma aba de instruções e as abas Moradores, Quartos, Despesas e Cobranças.
        <div><Button label="Baixar modelo" icon="pi pi-download" severity="secondary" outlined :loading="busy" @click="run(templateImportApi.download)" /></div>
      </li>
      <li><strong>Preencha</strong> com o histórico da casa (pode ser só os últimos meses).</li>
      <li>
        <strong>Envie aqui.</strong> Antes de gravar, você confere o que vai entrar.
        <div><StatementFilePicker label="Enviar planilha preenchida" accept=".xlsx" :loading="busy" @selected="pick" /></div>
      </li>
    </ol>

    <template v-if="preview">
      <Message v-for="warning in preview.warnings" :key="warning" severity="warn" :closable="false">{{ warning }}</Message>

      <h3>Meses</h3>
      <DataTable :value="preview.months" data-key="month" size="small">
        <Column header="Mês">
          <template #body="{ data }">{{ formatMonth(data.month) }}</template>
        </Column>
        <Column header="Moradores" class="col-money">
          <template #body="{ data }">{{ data.residents }}</template>
        </Column>
        <Column header="Despesas" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.expenses) }}</template>
        </Column>
        <Column header="Cobrado" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.charged) }}</template>
        </Column>
        <Column header="Pago" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.paid) }}</template>
        </Column>
        <Column header="Vai entrar como">
          <template #body="{ data }">
            <Tag v-if="data.alreadyExists" value="Já existe (fica como está)" severity="secondary" />
            <Tag v-else-if="data.willBeOpen" value="Mês aberto" severity="warn" />
            <Tag v-else value="Mês fechado" severity="success" />
          </template>
        </Column>
      </DataTable>

      <h3>Moradores</h3>
      <p class="names">
        <span v-for="r in preview.residents" :key="r.name" class="chip">
          {{ r.name }} <span class="muted">{{ r.alreadyExists ? '(já cadastrado)' : '(novo)' }}</span>
        </span>
      </p>
      <p v-if="preview.rooms" class="muted">{{ preview.rooms }} quarto(s) serão criados ou atualizados.</p>

      <Button label="Importar" icon="pi pi-check" :loading="busy" :disabled="!preview.months.some((m) => !m.alreadyExists)" @click="importNow" />
    </template>

    <Message v-if="result" severity="success" :closable="false">
      {{ result.importedMonths }} mês(es) importado(s).
      <template v-if="result.createdResidents.length"> Moradores novos: {{ result.createdResidents.join(', ') }}.</template>
      <template v-if="result.skippedMonths.length"> Já existiam: {{ result.skippedMonths.map(formatMonth).join(', ') }}.</template>
    </Message>
  </div>
</template>

<style scoped>
.template-import {
  display: grid;
  gap: 1rem;
  max-width: 56rem;
  padding: 0.5rem 0;
}

.steps {
  margin: 0;
  padding-left: 1.2rem;
  display: grid;
  gap: 0.75rem;
}

.steps li > div {
  margin-top: 0.4rem;
}

.names {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem;
}

.chip {
  padding: 0.15rem 0.6rem;
  border-radius: 999px;
  background: var(--paper);
  font-size: 0.88rem;
}
</style>
