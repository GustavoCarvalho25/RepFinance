<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'

withDefaults(defineProps<{ label: string; loading?: boolean; severity?: 'secondary'; accept?: string }>(), {
  accept: '.pdf,.ofx',
})
const emit = defineEmits<{ selected: [file: File] }>()

const input = ref<HTMLInputElement | null>(null)

function onChange(event: Event) {
  const target = event.target as HTMLInputElement
  const file = target.files?.[0]
  if (file) emit('selected', file)
  target.value = '' // allows choosing the same file again
}
</script>

<template>
  <input ref="input" type="file" :accept="accept" hidden @change="onChange" />
  <Button :label="label" icon="pi pi-upload" :loading="loading" :severity="severity" @click="input?.click()" />
</template>
