import { createRouter, createWebHistory } from 'vue-router'
import DashboardView from '../views/DashboardView.vue'

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', name: 'dashboard', component: DashboardView, meta: { title: 'Painel' } },
    {
      path: '/fechamento/:month?',
      name: 'closing',
      component: () => import('../views/ClosingView.vue'),
      props: true,
      meta: { title: 'Fechamento' },
    },
    {
      path: '/conferencia/:month?',
      name: 'settlement',
      component: () => import('../views/SettlementView.vue'),
      props: true,
      meta: { title: 'Conferência' },
    },
    { path: '/historico', name: 'history', component: () => import('../views/HistoryView.vue'), meta: { title: 'Histórico' } },
    {
      path: '/fluxo-de-caixa',
      name: 'cash-flow',
      component: () => import('../views/CashFlowView.vue'),
      meta: { title: 'Fluxo de caixa' },
    },
    {
      path: '/configuracoes',
      name: 'settings',
      component: () => import('../views/SettingsView.vue'),
      meta: { title: 'Configurações' },
    },
    // Old links from the first version
    { path: '/competencias/:month', redirect: (to) => `/fechamento/${String(to.params.month)}` },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})

router.afterEach((to) => {
  document.title = to.meta.title ? `${String(to.meta.title)} · RepFinance` : 'RepFinance'
})
