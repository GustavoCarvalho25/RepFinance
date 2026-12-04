<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink, RouterView } from 'vue-router'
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
</script>

<template>
  <div class="shell" :class="{ 'menu-open': menuOpen }">
    <aside class="sidebar">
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

    <button class="menu-toggle" type="button" :aria-expanded="menuOpen" aria-label="Menu" @click="menuOpen = !menuOpen">
      <i class="pi pi-bars" aria-hidden="true" />
    </button>

    <main class="content">
      <RouterView />
    </main>
  </div>

  <Toast position="bottom-right" />
  <ConfirmDialog />
</template>
