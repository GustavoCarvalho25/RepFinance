<script setup lang="ts">
import Tabs from 'primevue/tabs'
import TabList from 'primevue/tablist'
import Tab from 'primevue/tab'
import TabPanels from 'primevue/tabpanels'
import TabPanel from 'primevue/tabpanel'
import ResidentsTab from '../components/settings/ResidentsTab.vue'
import RoomsTab from '../components/settings/RoomsTab.vue'
import RecurringExpensesTab from '../components/settings/RecurringExpensesTab.vue'
import ImportRulesTab from '../components/settings/ImportRulesTab.vue'
import ImportSpreadsheetTab from '../components/settings/ImportSpreadsheetTab.vue'
import ExpenseCategoriesTab from '../components/settings/ExpenseCategoriesTab.vue'
import HouseTab from '../components/settings/HouseTab.vue'
import TemplateImportTab from '../components/settings/TemplateImportTab.vue'
import SelectButton from 'primevue/selectbutton'
import { ref } from 'vue'
import { useSession } from '../stores/session'

const session = useSession()

/** Most houses use the RepFin template; the old VaiDaNada spreadsheet keeps its own importer. */
const importMode = ref<'template' | 'legacy'>('template')
</script>

<template>
  <header class="page-header">
    <div>
      <h1>Configurações</h1>
      <p>O que se repete todo mês. As mudanças valem para os próximos meses; meses já publicados não mudam.</p>
    </div>
  </header>

  <Tabs value="residents" class="panel settings">
    <TabList>
      <Tab value="house">Casa</Tab>
      <Tab value="residents">Moradores</Tab>
      <Tab value="rooms">Quartos e notas</Tab>
      <Tab value="recurring">Contas fixas</Tab>
      <Tab value="categories">Categorias</Tab>
      <Tab value="rules">Regras do extrato</Tab>
      <Tab value="import">Importar planilha</Tab>
    </TabList>
    <TabPanels>
      <TabPanel value="house"><HouseTab /></TabPanel>
      <TabPanel value="residents"><ResidentsTab /></TabPanel>
      <TabPanel value="rooms"><RoomsTab /></TabPanel>
      <TabPanel value="recurring"><RecurringExpensesTab /></TabPanel>
      <TabPanel value="categories"><ExpenseCategoriesTab /></TabPanel>
      <TabPanel value="rules"><ImportRulesTab /></TabPanel>
      <TabPanel value="import">
        <SelectButton
          v-if="session.house?.legacySpreadsheetImport"
          v-model="importMode"
          :options="[
            { label: 'Modelo do RepFin', value: 'template' },
            { label: 'Planilha da VaiDaNada (formato antigo)', value: 'legacy' },
          ]"
          option-label="label"
          option-value="value"
          :allow-empty="false"
          aria-label="Formato da planilha"
          class="import-mode"
        />
        <TemplateImportTab v-if="importMode === 'template' || !session.house?.legacySpreadsheetImport" />
        <ImportSpreadsheetTab v-else />
      </TabPanel>
    </TabPanels>
  </Tabs>
</template>

<style scoped>
.settings {
  padding: 0.5rem 0.5rem 1rem;
}

.import-mode {
  margin-bottom: 1rem;
}
</style>
