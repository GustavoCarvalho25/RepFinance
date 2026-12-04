<script setup lang="ts">
import { useNotifications } from '../stores/notifications'

const notifications = useNotifications()
</script>

<template>
  <div class="toasts" aria-live="polite">
    <div
      v-for="toast in notifications.toasts"
      :key="toast.id"
      class="toast"
      :class="toast.kind"
      role="status"
      @click="notifications.dismiss(toast.id)"
    >
      {{ toast.message }}
    </div>
  </div>
</template>
