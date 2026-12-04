import { createRouter, createWebHistory } from 'vue-router'
import DashboardView from '../views/DashboardView.vue'
import { whenSignedOut } from '../api/http'
import { useSession } from '../stores/session'

declare module 'vue-router' {
  interface RouteMeta {
    title?: string
    /** Open without signing in (sign-in, sign-up). */
    public?: boolean
    /** Full page, without the house menu. */
    bare?: boolean
    /** Open also when already signed in (an invite can be accepted by a signed-in person). */
    anyone?: boolean
    /** Residents can open it (the portal); everything else in a house is for treasurers. */
    resident?: boolean
  }
}

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/entrar', name: 'login', component: () => import('../views/LoginView.vue'), meta: { title: 'Entrar', public: true, bare: true } },
    {
      path: '/cadastro',
      name: 'register',
      component: () => import('../views/RegisterView.vue'),
      meta: { title: 'Criar conta', public: true, bare: true },
    },
    {
      path: '/esqueci-senha',
      name: 'forgot-password',
      component: () => import('../views/ForgotPasswordView.vue'),
      meta: { title: 'Esqueci a senha', public: true, bare: true },
    },
    {
      path: '/redefinir-senha',
      name: 'reset-password',
      component: () => import('../views/ResetPasswordView.vue'),
      meta: { title: 'Nova senha', public: true, bare: true, anyone: true },
    },
    {
      path: '/convite/:token',
      name: 'invite',
      component: () => import('../views/AcceptInviteView.vue'),
      props: true,
      meta: { title: 'Convite', public: true, bare: true, anyone: true },
    },
    { path: '/admin', name: 'admin', component: () => import('../views/AdminView.vue'), meta: { title: 'Admin', bare: true } },
    { path: '/casas', name: 'houses', component: () => import('../views/HousesView.vue'), meta: { title: 'Suas casas', bare: true } },
    // "/" opens the last house used (see the guard below)
    { path: '/', name: 'home', component: () => import('../views/HousesView.vue'), meta: { bare: true } },

    // Everything about one house: /c/{houseId}/...  Named links keep the current house on their own.
    {
      path: '/c/:houseId',
      children: [
        { path: '', name: 'dashboard', component: DashboardView, meta: { title: 'Painel' } },
        { path: 'minha-conta', name: 'portal', component: () => import('../views/PortalView.vue'), meta: { title: 'Minha conta', resident: true } },
        {
          path: 'fechamento/:month?',
          name: 'closing',
          component: () => import('../views/ClosingView.vue'),
          props: true,
          meta: { title: 'Fechamento' },
        },
        {
          path: 'conferencia/:month?',
          name: 'settlement',
          component: () => import('../views/SettlementView.vue'),
          props: true,
          meta: { title: 'Conferência' },
        },
        { path: 'historico', name: 'history', component: () => import('../views/HistoryView.vue'), meta: { title: 'Histórico' } },
        {
          path: 'fluxo-de-caixa',
          name: 'cash-flow',
          component: () => import('../views/CashFlowView.vue'),
          meta: { title: 'Fluxo de caixa' },
        },
        {
          path: 'configuracoes',
          name: 'settings',
          component: () => import('../views/SettingsView.vue'),
          meta: { title: 'Configurações' },
        },
      ],
    },

    // Links from before houses existed open the same page in the last house
    { path: '/fechamento/:month?', redirect: (to) => ({ name: 'home', query: { next: 'closing', month: to.params.month } }) },
    { path: '/:pathMatch(.*)*', redirect: '/' },
  ],
})

router.beforeEach(async (to) => {
  const session = useSession()
  if (!session.loaded) await session.load()

  if (to.meta.public) return session.me && !to.meta.anyone ? { name: 'home' } : true
  if (!session.me) return { name: 'login', query: to.fullPath === '/' ? {} : { redirect: to.fullPath } }

  if (to.name === 'admin' && !session.me.isPlatformAdmin) return { name: 'home' }

  if (to.name === 'home') {
    const id = session.preferredHouseId()
    if (!id) return { name: 'houses' }
    const role = session.houses.find((h) => h.id === id)?.role
    const isResident = role === 'Resident' || role === 'Guest'
    const next = isResident ? 'portal' : typeof to.query.next === 'string' ? to.query.next : 'dashboard'
    return { name: next, params: { houseId: id, ...(to.query.month && !isResident ? { month: String(to.query.month) } : {}) } }
  }

  const houseId = typeof to.params.houseId === 'string' ? to.params.houseId : null
  if (houseId) {
    const house = session.houses.find((h) => h.id === houseId)
    if (!house) return { name: 'houses' }
    session.selectHouse(houseId)
    // Residents only see their own page
    if ((house.role === 'Resident' || house.role === 'Guest') && !to.meta.resident) return { name: 'portal', params: { houseId } }
  }
  return true
})

router.afterEach((to) => {
  const session = useSession()
  const house = to.params.houseId ? session.house?.name : null
  document.title = [to.meta.title, house, 'RepFin'].filter(Boolean).join(' · ')
})

// Session expired somewhere (401 from the API): back to the sign-in page, then to where the person was
whenSignedOut(() => {
  const session = useSession()
  session.clear()
  const current = router.currentRoute.value
  if (!current.meta.public) router.push({ name: 'login', query: { redirect: current.fullPath } })
})
