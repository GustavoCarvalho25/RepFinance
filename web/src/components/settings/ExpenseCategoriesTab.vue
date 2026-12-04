<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Select from 'primevue/select'
import { expenseCatalogApi } from '../../api/settings'
import ColumnFilter from '../ColumnFilter.vue'
import { useTableFilters } from '../../composables/useTableFilters'
import { useAction } from '../../composables/useAction'
import type { ExpenseCategory, ExpenseDescription } from '../../types/api'
import { categoryLabels, categoryOptions, formatCurrency, formatMonth } from '../../utils/format'

/**
 * Categories of the whole history. Changing one here moves that expense in every month at once
 * (e.g. the dog's column of the old spreadsheet, imported as "Outros", becomes "Pet").
 */
const { run } = useAction()
const descriptions = ref<ExpenseDescription[]>([])

onMounted(load)

async function load() {
  descriptions.value = (await run(expenseCatalogApi.list)) ?? []
}

async function recategorize(row: ExpenseDescription, to: ExpenseCategory) {
  if (to === row.category) return
  const result = await run(() => expenseCatalogApi.recategorize(row.description, row.category, to))
  if (result) {
    await run(load, `${row.description}: ${result.changed} lançamento(s) agora em ${categoryLabels[to]}`)
  }
}

const filters = useTableFilters('description', '_category', '_count', '_total', '_period')
const rows = computed(() =>
  descriptions.value.map((d) => ({
    ...d,
    key: `${d.category}|${d.description}`,
    _category: categoryLabels[d.category],
    _count: String(d.count),
    _total: formatCurrency(d.total),
    _period: d.firstMonth === d.lastMonth ? formatMonth(d.firstMonth) : `${formatMonth(d.firstMonth)} a ${formatMonth(d.lastMonth)}`,
  })),
)
</script>

<template>
  <div class="panel-header">
    <p>
      Cada despesa diferente de todo o histórico. Mudar a categoria aqui muda em todos os meses de uma vez, inclusive nos
      fechados: a categoria só agrupa a análise do Painel e não muda o que ninguém pagou. Só o aluguel não troca de
      categoria em meses fechados, porque ele é dividido pela nota dos quartos.
    </p>
  </div>

  <DataTable :value="rows" data-key="key" size="small" paginator :rows="15" v-model:filters="filters" filter-display="row">
    <template #empty>Nenhuma despesa lançada ainda.</template>
    <Column field="description" header="Despesa" filter-field="description" :show-filter-menu="false">
      <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
    </Column>
    <Column header="Categoria" filter-field="_category" :show-filter-menu="false">
      <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">
        <Select
          :model-value="data.category"
          :options="categoryOptions"
          option-label="label"
          option-value="value"
          size="small"
          :aria-label="`Categoria de ${data.description}`"
          @update:model-value="(value: ExpenseCategory) => recategorize(data as ExpenseDescription, value)"
        />
      </template>
    </Column>
    <Column header="Meses" class="col-money" filter-field="_count" :show-filter-menu="false">
      <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">{{ data.count }}</template>
    </Column>
    <Column header="Total" class="col-money" filter-field="_total" :show-filter-menu="false">
      <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">{{ data._total }}</template>
    </Column>
    <Column header="Período" filter-field="_period" :show-filter-menu="false">
      <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">{{ data._period }}</template>
    </Column>
  </DataTable>
</template>
