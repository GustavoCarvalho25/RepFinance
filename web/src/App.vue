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
  <div class="shell" :class="{ 'menu-open': menuOpen }" @keydown="onKeydown">
    <header class="topbar">
      <button class="menu-toggle" type="button" :aria-expanded="menuOpen" aria-controls="sidebar" aria-label="Abrir menu" @click="menuOpen = !menuOpen">
        <i :class="menuOpen ? 'pi pi-times' : 'pi pi-bars'" aria-hidden="true" />
      </button>
      <span class="topbar-title">{{ pageTitle }}</span>
    </header>

    <aside id="sidebar" class="sidebar">
      <RouterLink to="/" class="brand" @click="menuOpen = false">
        <span class="brand-mark" aria-hidden="true">R</span>
        <span>RepFinance</span>
      </RouterLink>

      <nav aria-label="Principal">
        <RouterLink
          v-for="link in links"
          :key="link.to"
          :to="link.to"
          class="nav-link"
          :exact-active-class="link.to === '/' ? 'is-active' : ''"
          :active-class="link.to === '/' ? '' : 'is-active'"
          @click="menuOpen = false"
        >
          <i :class="link.icon" aria-hidden="true" />
          {{ link.label }}
        </RouterLink>
      </nav>
    </aside>

    <div class="backdrop" aria-hidden="true" @click="menuOpen = false" />

    <main class="content">
      <RouterView />
    </main>
  </div>

  <Toast position="bottom-right" :breakpoints="{ '640px': { width: 'calc(100vw - 1.5rem)', right: '0.75rem', left: '0.75rem' } }" />
  <ConfirmDialog :breakpoints="{ '640px': 'calc(100vw - 1.5rem)' }" />
</template>
