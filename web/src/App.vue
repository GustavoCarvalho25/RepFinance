<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink, RouterView, useRoute } from 'vue-router'
import Toast from 'primevue/toast'
import ConfirmDialog from 'primevue/confirmdialog'

const links = [
  { to: '/', label: 'Painel', icon: 'pi pi-chart-bar' },
  { to: '/fechamento', label: 'Fechamento', icon: 'pi pi-calculator' },
  { to: '/conferencia', label: 'Conferência', icon: 'pi pi-check-square' },
  { to: '/fluxo-de-caixa', label: 'Fluxo de caixa', icon: 'pi pi-wallet' },
  { to: '/historico', label: 'Histórico', icon: 'pi pi-history' },
  { to: '/configuracoes', label: 'Configurações', icon: 'pi pi-cog' },
]

const menuOpen = ref(false)
const route = useRoute()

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
const pageTitle = computed(() => {
  const current = links.filter((l) => l.to !== '/').find((l) => route.path.startsWith(l.to))
  return current?.label ?? 'Painel'
})

watch(() => route.fullPath, () => (menuOpen.value = false))

function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') menuOpen.value = false
}
</script>

<template>
  <div class="shell" :class="{ 'menu-open': menuOpen, 'is-collapsed': collapsed }" @keydown="onKeydown">
    <header class="topbar">
      <button class="menu-toggle" type="button" :aria-expanded="menuOpen" aria-controls="sidebar" aria-label="Abrir menu" @click="menuOpen = !menuOpen">
        <i :class="menuOpen ? 'pi pi-times' : 'pi pi-bars'" aria-hidden="true" />
      </button>
      <span class="topbar-title">{{ pageTitle }}</span>
    </header>

    <aside id="sidebar" class="sidebar">
      <RouterLink to="/" class="brand" @click="menuOpen = false">
        <span class="brand-mark" aria-hidden="true">R</span>
        <span class="nav-label">RepFinance</span>
      </RouterLink>

      <nav aria-label="Principal">
        <RouterLink
          v-for="link in links"
          :key="link.to"
          :to="link.to"
          class="nav-link"
          :exact-active-class="link.to === '/' ? 'is-active' : ''"
          :active-class="link.to === '/' ? '' : 'is-active'"
          v-tooltip.right="collapsed ? link.label : undefined"
          :aria-label="collapsed ? link.label : undefined"
          @click="menuOpen = false"
        >
          <i :class="link.icon" aria-hidden="true" />
          <span class="nav-label">{{ link.label }}</span>
        </RouterLink>
      </nav>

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
    </aside>

    <div class="backdrop" aria-hidden="true" @click="menuOpen = false" />

    <main class="content">
      <RouterView />
    </main>
  </div>

  <Toast position="bottom-right" :breakpoints="{ '640px': { width: 'calc(100vw - 1.5rem)', right: '0.75rem', left: '0.75rem' } }" />
  <ConfirmDialog :breakpoints="{ '640px': 'calc(100vw - 1.5rem)' }" />
</template>
