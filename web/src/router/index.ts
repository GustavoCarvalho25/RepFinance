import { createRouter, createWebHistory } from 'vue-router'
import BillingPeriodsView from '../views/BillingPeriodsView.vue'

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', redirect: '/competencias' },
    { path: '/competencias', name: 'billing-periods', component: BillingPeriodsView },
    {
      path: '/competencias/:month',
      name: 'billing-period',
      component: () => import('../views/BillingPeriodDetailView.vue'),
      props: true,
    },
    { path: '/moradores', name: 'residents', component: () => import('../views/ResidentsView.vue') },
    { path: '/quartos', name: 'rooms', component: () => import('../views/RoomsView.vue') },
  ],
})
