<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import AppToasts from './components/AppToasts.vue'
</script>

<template>
  <header class="topbar">
    <RouterLink to="/" class="brand">🏠 RepFinance</RouterLink>
    <nav>
      <RouterLink to="/competencias">Competências</RouterLink>
      <RouterLink to="/moradores">Moradores</RouterLink>
      <RouterLink to="/quartos">Quartos</RouterLink>
    </nav>
  </header>

  <main class="container">
    <RouterView />
  </main>

  <AppToasts />
</template>
