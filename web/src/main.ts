import { createApp } from 'vue'
import { createPinia } from 'pinia'
import PrimeVue from 'primevue/config'
import ToastService from 'primevue/toastservice'
import ConfirmationService from 'primevue/confirmationservice'
import Tooltip from 'primevue/tooltip'
import '@fontsource-variable/bricolage-grotesque'
import '@fontsource-variable/figtree'
import 'primeicons/primeicons.css'
import App from './App.vue'
import { router } from './router'
import { RepFinancePreset } from './theme'
import { ptBR } from './locale'
import './assets/main.css'
import { labelTableCells } from './utils/mobileTables'

createApp(App)
  .use(createPinia())
  .use(router)
  .use(PrimeVue, {
    theme: { preset: RepFinancePreset, options: { darkModeSelector: false } },
    locale: ptBR,
  })
  .use(ToastService)
  .use(ConfirmationService)
  .directive('tooltip', Tooltip)
  .mount('#app')

labelTableCells()
