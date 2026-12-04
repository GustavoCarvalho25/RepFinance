<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import { useAction } from '../../composables/useAction'
import { useSession } from '../../stores/session'
import { applyBranding, colorPresets, contrastWithWhite, defaultColors, isHexColor } from '../../utils/branding'

/** The house itself: its name and its colours (the treasurer chooses; the screens follow). */
const session = useSession()
const { busy, run } = useAction()

const name = ref(session.house?.name ?? '')
watch(() => session.house?.name, (value) => (name.value = value ?? ''))

async function saveName() {
  const id = session.houseId
  if (!id || !name.value.trim()) return
  await run(() => session.renameHouse(id, name.value.trim()), 'Nome salvo')
}

// ---------- colours ----------

const saved = computed(() => ({
  primary: session.house?.primaryColor ?? defaultColors.primary,
  sidebar: session.house?.sidebarColor ?? defaultColors.sidebar,
}))
const primary = ref(saved.value.primary)
const sidebar = ref(saved.value.sidebar)

// Preview while choosing: the whole screen changes before saving
watch([primary, sidebar], ([p, s]) => {
  if (isHexColor(p) && isHexColor(s)) applyBranding(p, s)
})

// Leaving without saving puts the saved colours back
onBeforeUnmount(() => applyBranding(session.house?.primaryColor, session.house?.sidebarColor))

const changed = computed(() => primary.value.toLowerCase() !== saved.value.primary || sidebar.value.toLowerCase() !== saved.value.sidebar)
const valid = computed(() => isHexColor(primary.value) && isHexColor(sidebar.value))
const lowContrast = computed(() => valid.value && contrastWithWhite(primary.value) < 4.5)

function pick(preset: { primary: string; sidebar: string }) {
  primary.value = preset.primary
  sidebar.value = preset.sidebar
}

async function saveColors() {
  const id = session.houseId
  if (!id || !valid.value) return
  const isDefault = primary.value.toLowerCase() === defaultColors.primary && sidebar.value.toLowerCase() === defaultColors.sidebar
  await run(
    () => session.changeColors(id, isDefault ? null : primary.value, isDefault ? null : sidebar.value),
    isDefault ? 'Cores do RepFin de volta' : 'Cores salvas',
  )
}
</script>

<template>
  <div class="house-tab">
    <form class="form-grid block" @submit.prevent="saveName">
      <h3>Nome</h3>
      <div class="field">
        <label for="house-name">Nome da casa</label>
        <InputText id="house-name" v-model="name" fluid />
        <small>Aparece no menu, no título da página e para quem você convidar.</small>
      </div>
      <div>
        <Button type="submit" label="Salvar nome" :loading="busy" :disabled="!name.trim() || name.trim() === session.house?.name" />
      </div>
    </form>

    <form class="form-grid block" @submit.prevent="saveColors">
      <div>
        <h3>Cores</h3>
        <p class="muted">A cor principal pinta botões e destaques; a do menu pinta a barra lateral. Escolha e veja a tela mudar antes de salvar.</p>
      </div>

      <ul class="presets" aria-label="Combinações prontas">
        <li v-for="preset in colorPresets" :key="preset.name">
          <button
            type="button"
            class="preset"
            :class="{ 'is-selected': preset.primary === primary.toLowerCase() && preset.sidebar === sidebar.toLowerCase() }"
            :aria-pressed="preset.primary === primary.toLowerCase() && preset.sidebar === sidebar.toLowerCase()"
            @click="pick(preset)"
          >
            <span class="preset-swatch" :style="{ background: `linear-gradient(90deg, ${preset.sidebar} 0 35%, ${preset.primary} 35%)` }" aria-hidden="true" />
            {{ preset.name }}
          </button>
        </li>
      </ul>

      <div class="color-fields">
        <div class="field">
          <label for="primary-color">Cor principal</label>
          <div class="color-input">
            <input v-model="primary" type="color" aria-label="Escolher a cor principal" />
            <InputText id="primary-color" v-model="primary" maxlength="7" />
          </div>
        </div>
        <div class="field">
          <label for="sidebar-color">Cor do menu</label>
          <div class="color-input">
            <input v-model="sidebar" type="color" aria-label="Escolher a cor do menu" />
            <InputText id="sidebar-color" v-model="sidebar" maxlength="7" />
          </div>
        </div>
      </div>

      <Message v-if="!valid" severity="warn" :closable="false">Escreva as cores como #RRGGBB (por exemplo, #1e7a4f).</Message>
      <Message v-else-if="lowContrast" severity="warn" :closable="false">
        Essa cor principal é clara: o texto branco dos botões fica difícil de ler. Prefira um tom mais escuro.
      </Message>

      <div class="actions">
        <Button type="submit" label="Salvar cores" :loading="busy" :disabled="!valid || !changed" />
        <Button type="button" label="Usar as cores do RepFin" text @click="pick(defaultColors)" />
      </div>
    </form>
  </div>
</template>

<style scoped>
.house-tab {
  display: grid;
  gap: 2rem;
  max-width: 40rem;
  padding: 0.5rem 0;
}

.block h3 {
  margin-bottom: 0.25rem;
}

.presets {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
}

.preset {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.4rem 0.75rem 0.4rem 0.4rem;
  border: 1px solid var(--line);
  border-radius: 999px;
  background: var(--surface);
  font: inherit;
  font-size: 0.9rem;
  color: inherit;
  cursor: pointer;
}

.preset.is-selected {
  border-color: var(--jabuticaba);
  box-shadow: 0 0 0 1px var(--jabuticaba);
}

.preset-swatch {
  width: 1.6rem;
  height: 1.6rem;
  border-radius: 50%;
}

.color-fields {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 1rem;
}

.color-input {
  display: flex;
  gap: 0.5rem;
  align-items: center;
}

.color-input input[type='color'] {
  width: 2.75rem;
  height: 2.5rem;
  padding: 0.15rem;
  border: 1px solid var(--line);
  border-radius: var(--radius-control);
  background: var(--surface);
  cursor: pointer;
}

.color-input :deep(.p-inputtext) {
  flex: 1;
  min-width: 0;
  font-family: ui-monospace, monospace;
}

@media (max-width: 640px) {
  .color-fields {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
