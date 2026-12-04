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
      <TabPanel value="import"><ImportSpreadsheetTab /></TabPanel>
    </TabPanels>
  </Tabs>
</template>

<style scoped>
.settings {
  padding: 0.5rem 0.5rem 1rem;
}
</style>
