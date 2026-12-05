<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'
import Toast from 'primevue/toast'
import ConfirmDialog from 'primevue/confirmdialog'
import Select from 'primevue/select'
import { useSession } from './stores/session'
import { applyBranding } from './utils/branding'
import { isDark } from './utils/colorMode'
import ColorModeToggle from './components/ColorModeToggle.vue'
import DivoLogo from './components/brand/DivoLogo.vue'

// Named routes: the house in the URL (/c/{houseId}/...) is kept by the router
const treasurerLinks = [
  { name: 'dashboard', label: 'Painel', icon: 'pi pi-chart-bar' },
  { name: 'closing', label: 'Fechamento', icon: 'pi pi-calculator' },
  { name: 'settlement', label: 'Conferência', icon: 'pi pi-check-square' },
  { name: 'cash-flow', label: 'Fluxo de caixa', icon: 'pi pi-wallet' },
  { name: 'history', label: 'Histórico', icon: 'pi pi-history' },
  { name: 'settings', label: 'Configurações', icon: 'pi pi-cog' },
  { name: 'portal', label: 'Minha conta', icon: 'pi pi-user' },
]
const residentLinks = [{ name: 'portal', label: 'Minha conta', icon: 'pi pi-user' }]

const session = useSession()
/** Residents only have their own page; treasurers (and platform admins) have everything. */
const links = computed(() => (session.house?.role === 'Resident' || session.house?.role === 'Guest' ? residentLinks : treasurerLinks))
const router = useRouter()
const route = useRoute() // before anything below reads it (the colour watcher runs immediately)

// The free host sleeps after a while without visits: if the first answer is slow, say what is happening
const waking = ref(false)
onMounted(() => {
  const slow = setTimeout(() => (waking.value = true), 2500)
  fetch('/health')
    .catch(() => undefined)
    .finally(() => {
      clearTimeout(slow)
      waking.value = false
    })
})

/** Switching house keeps the same screen (fechamento of one house → fechamento of the other). */
function switchHouse(houseId: string) {
  const target = session.houses.find((h) => h.id === houseId)
  if (target?.role === 'Resident' || target?.role === 'Guest') return router.push({ name: 'portal', params: { houseId } })
  const name = typeof route.name === 'string' && treasurerLinks.some((l) => l.name === route.name) ? route.name : 'dashboard'
  // The month belongs to the previous house: the other house opens its own current month
  const params = name === 'closing' || name === 'settlement' ? { houseId, month: '' } : { houseId }
  router.push({ name, params })
}

// Inside a house the screens take its colours; sign-in and the house list keep Divo's
watch(
  () => [route.meta.bare, session.house?.primaryColor, session.house?.sidebarColor, isDark.value] as const,
  ([bare, primary, sidebar, dark]) => (bare ? applyBranding(null, null, dark) : applyBranding(primary, sidebar, dark)),
  { immediate: true },
)

async function logout() {
  await session.logout()
  router.replace({ name: 'login' })
}

const menuOpen = ref(false)

/** Desktop only: the sidebar shrinks to its icons. Remembered in this browser. */
const collapsed = ref(readCollapsed())
function readCollapsed() {
  try {
    return localStorage.getItem('repfinance.sidebar') === 'collapsed'
  } catch {
    return false
  }
}
watch(collapsed, (value) => {
  try {
    localStorage.setItem('repfinance.sidebar', value ? 'collapsed' : 'expanded')
  } catch {
    /* not remembered */
  }
})

/** Name of the current page, shown in the phone's top bar. */
const pageTitle = computed(() => links.value.find((l) => l.name === route.name)?.label ?? 'Painel')

watch(() => route.fullPath, () => (menuOpen.value = false))

function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') menuOpen.value = false
}
</script>

<template>
  <RouterView v-if="route.meta.bare" />

  <div v-else class="shell" :class="{ 'menu-open': menuOpen, 'is-collapsed': collapsed }" @keydown="onKeydown">
    <header class="topbar">
      <button class="menu-toggle" type="button" :aria-expanded="menuOpen" aria-controls="sidebar" aria-label="Abrir menu" @click="menuOpen = !menuOpen">
        <i :class="menuOpen ? 'pi pi-times' : 'pi pi-bars'" aria-hidden="true" />
      </button>
      <span class="topbar-title">{{ pageTitle }}</span>
    </header>

    <aside id="sidebar" class="sidebar">
      <RouterLink :to="{ name: links[0]!.name }" class="brand" @click="menuOpen = false">
        <span class="brand-mark" aria-hidden="true">{{ session.house?.name.charAt(0).toUpperCase() ?? 'D' }}</span>
        <span class="nav-label">{{ session.house?.name ?? 'Divo' }}</span>
      </RouterLink>

      <div v-if="session.houses.length > 1" class="house-switch nav-label">
        <Select
          :model-value="session.houseId"
          :options="session.houses"
          option-label="name"
          option-value="id"
          aria-label="Trocar de casa"
          fluid
          @update:model-value="switchHouse"
        />
      </div>

      <nav aria-label="Principal">
        <RouterLink
          v-for="link in links"
          :key="link.name"
          :to="{ name: link.name }"
          class="nav-link"
          :class="{ 'is-active': route.name === link.name }"
          v-tooltip.right="collapsed ? link.label : undefined"
          :aria-label="collapsed ? link.label : undefined"
          @click="menuOpen = false"
        >
          <i :class="link.icon" aria-hidden="true" />
          <span class="nav-label">{{ link.label }}</span>
        </RouterLink>
      </nav>

      <div class="sidebar-foot">
        <ColorModeToggle menu :collapsed="collapsed" />
        <RouterLink :to="{ name: 'houses' }" class="nav-link small" v-tooltip.right="collapsed ? 'Suas casas' : undefined" @click="menuOpen = false">
          <i class="pi pi-home" aria-hidden="true" />
          <span class="nav-label">Suas casas</span>
        </RouterLink>
        <RouterLink v-if="session.me?.isPlatformAdmin" :to="{ name: 'admin' }" class="nav-link small" v-tooltip.right="collapsed ? 'Admin' : undefined" @click="menuOpen = false">
          <i class="pi pi-shield" aria-hidden="true" />
          <span class="nav-label">Admin da plataforma</span>
        </RouterLink>
        <button type="button" class="nav-link small as-button" v-tooltip.right="collapsed ? 'Sair' : undefined" @click="logout">
          <i class="pi pi-sign-out" aria-hidden="true" />
          <span class="nav-label">Sair ({{ session.me?.name }})</span>
        </button>
      </div>

      <button
        type="button"
        class="collapse-toggle"
        :aria-expanded="!collapsed"
        aria-controls="sidebar"
        v-tooltip.right="collapsed ? 'Abrir menu' : undefined"
        @click="collapsed = !collapsed"
      >
        <i :class="collapsed ? 'pi pi-angle-double-right' : 'pi pi-angle-double-left'" aria-hidden="true" />
        <span class="nav-label">Recolher menu</span>
      </button>

      <p class="made-with" title="Feito com Divo">
        <DivoLogo variant="mono" />
        <span class="nav-label">feito com Divo</span>
      </p>
    </aside>

    <div class="backdrop" aria-hidden="true" @click="menuOpen = false" />

    <main class="content">
      <!-- A new house remounts the screen, so nothing from the previous house stays on it -->
      <RouterView :key="String(route.params.houseId ?? '') + (isDark ? ':dark' : '')" />
    </main>
  </div>

  <p v-if="waking" class="waking" role="status">Acordando o Divo… o primeiro acesso depois de um tempo parado leva até um minuto.</p>
  <Toast position="bottom-right" :breakpoints="{ '640px': { width: 'calc(100vw - 1.5rem)', right: '0.75rem', left: '0.75rem' } }" />
  <ConfirmDialog :breakpoints="{ '640px': 'calc(100vw - 1.5rem)' }" />
</template>
