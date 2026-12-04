<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Tag from 'primevue/tag'
import { residentsApi } from '../../api/settings'
import { invitesApi, membersApi, type HouseMember } from '../../api/portal'
import Select from 'primevue/select'
import { useSession } from '../../stores/session'
import { formatDateTime } from '../../utils/format'
import ColumnFilter from '../ColumnFilter.vue'
import { useTableFilters } from '../../composables/useTableFilters'
import { useAction } from '../../composables/useAction'
import type { Resident } from '../../types/api'

const { busy, run } = useAction()
const residents = ref<Resident[]>([])
const dialog = ref(false)
const editing = ref<Resident | null>(null)
const form = ref({ name: '', statementName: '' })

onMounted(async () => {
  residents.value = (await run(residentsApi.list)) ?? []
})

function edit(resident: Resident | null) {
  editing.value = resident
  form.value = { name: resident?.name ?? '', statementName: resident?.statementName ?? '' }
  dialog.value = true
}

async function save() {
  const name = form.value.name.trim()
  const statementName = form.value.statementName.trim() || null
  if (!name) return

  const saved = await run(async () => {
    if (editing.value) return residentsApi.update(editing.value.id, name, statementName)
    const created = await residentsApi.create(name)
    return statementName ? residentsApi.update(created.id, name, statementName) : created
  }, 'Morador salvo')

  if (saved) {
    residents.value = [...residents.value.filter((r) => r.id !== saved.id), saved].sort((a, b) => a.name.localeCompare(b.name))
    dialog.value = false
  }
}

async function toggleActive(resident: Resident) {
  const saved = await run(() => (resident.isActive ? residentsApi.deactivate(resident.id) : residentsApi.reactivate(resident.id)))
  if (saved) residents.value = residents.value.map((r) => (r.id === saved.id ? saved : r))
}

// ---------- accounts: who signs in as which resident ----------

const session = useSession()
const members = ref<HouseMember[]>([])
onMounted(loadMembers)

async function loadMembers() {
  members.value = (await run(membersApi.list)) ?? []
}

const accountOf = (resident: Resident) => members.value.find((m) => m.residentId === resident.id) ?? null

const linkDialog = ref(false)
const linking = ref<Resident | null>(null)
const linkUserId = ref<string | null>(null)
const memberOptions = computed(() =>
  members.value.map((m) => ({
    value: m.userId,
    label: `${m.name}${m.userId === session.me?.id ? ' (você)' : ''}${m.role === 'Guest' ? ' (aguardando)' : ''}${m.residentName ? `, hoje é ${m.residentName}` : ''}`,
  })),
)

function openLink(resident: Resident) {
  linking.value = resident
  linkUserId.value = null
  linkDialog.value = true
}

async function saveLink() {
  const resident = linking.value
  if (!resident || !linkUserId.value) return
  if (await run(() => membersApi.link(resident.id, linkUserId.value), `Conta vinculada a ${resident.name}`)) {
    linkDialog.value = false
    residents.value = (await run(residentsApi.list)) ?? residents.value
    await loadMembers()
  }
}

async function unlink(resident: Resident) {
  if (await run(() => membersApi.link(resident.id, null), `${resident.name} sem conta vinculada`)) {
    residents.value = (await run(residentsApi.list)) ?? residents.value
    await loadMembers()
  }
}

// ---------- invite to the portal ----------

const inviteDialog = ref(false)
const invite = ref<{ resident: Resident | null; url: string; expiresAt: string } | null>(null)

async function createInvite(resident: Resident | null) {
  const link = await run(() => (resident ? invitesApi.create(resident.id) : invitesApi.createForHouse()))
  if (!link) return
  invite.value = { resident, url: `${window.location.origin}/convite/${link.token}`, expiresAt: link.expiresAt }
  inviteDialog.value = true
}

/** People who joined through the general link and wait for a resident. */
const waiting = computed(() => members.value.filter((m) => m.role === 'Guest'))

const copied = ref(false)
async function copyInvite() {
  if (!invite.value) return
  await navigator.clipboard.writeText(invite.value.url)
  copied.value = true
  setTimeout(() => (copied.value = false), 2000)
}

const whatsAppUrl = computed(() =>
  invite.value
    ? `https://wa.me/?text=${encodeURIComponent(
        invite.value.resident
          ? `Oi, ${invite.value.resident.name}! Este é o seu acesso às contas da casa: ${invite.value.url}`
          : `Entre nas contas da casa por este link: ${invite.value.url}`,
      )}`
    : '#',
)

const filters = useTableFilters('name', '_statement', '_status')
const rows = computed(() =>
  residents.value.map((r) => ({ ...r, _statement: r.statementName ?? 'igual ao nome', _status: r.isActive ? 'Mora na rep' : 'Saiu' })),
)

</script>

<template>
  <div class="panel-header">
    <p>Quem saiu da rep fica no histórico; só não entra nos próximos meses.</p>
    <span class="actions">
      <Button label="Convidar para a casa" icon="pi pi-link" severity="secondary" outlined @click="createInvite(null)" />
      <Button label="Novo morador" icon="pi pi-plus" @click="edit(null)" />
    </span>
  </div>

  <div v-if="waiting.length" class="waiting">
    <strong>Aguardando vínculo:</strong>
    <span v-for="m in waiting" :key="m.userId" class="muted">{{ m.name }} ({{ m.email }})</span>
    <small class="muted">Use "Vincular conta" no morador de cada um.</small>
  </div>

  <DataTable :value="rows" data-key="id" size="small" v-model:filters="filters" filter-display="row">
    <template #empty>Nenhum morador cadastrado.</template>
    <Column field="name" header="Nome" sortable filter-field="name" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
    <Column header="Nome no extrato" filter-field="_statement" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">
        <span v-if="data.statementName">{{ data.statementName }}</span>
        <span v-else class="muted">igual ao nome</span>
      </template>
    </Column>
    <Column header="Situação" filter-field="_status" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
      <template #body="{ data }">
        <Tag :value="data.isActive ? 'Mora na rep' : 'Saiu'" :severity="data.isActive ? 'success' : 'secondary'" />
      </template>
    </Column>
    <Column header="Acesso">
      <template #body="{ data }">
        <span v-if="data.hasAccess" class="access">
          <Tag :value="accountOf(data)?.name ?? 'Tem acesso'" severity="info" icon="pi pi-user" />
          <Button label="Desvincular" size="small" text severity="secondary" @click="unlink(data)" />
        </span>
        <span v-else-if="data.isActive" class="access">
          <Button label="Vincular conta" icon="pi pi-user-plus" size="small" text @click="openLink(data)" />
          <Button label="Convidar" icon="pi pi-link" size="small" text severity="secondary" @click="createInvite(data)" />
        </span>
      </template>
    </Column>
    <Column header-style="width: 14rem">
      <template #body="{ data }">
        <span class="actions">
          <Button label="Editar" size="small" text @click="edit(data)" />
          <Button :label="data.isActive ? 'Saiu da rep' : 'Voltou'" size="small" text severity="secondary" @click="toggleActive(data)" />
        </span>
      </template>
    </Column>
  </DataTable>

  <Dialog v-model:visible="linkDialog" modal :header="linking ? `Quem é ${linking.name}?` : 'Vincular conta'" :style="{ width: '30rem' }">
    <form class="form-grid" @submit.prevent="saveLink">
      <p class="muted">
        Escolha a conta de quem é {{ linking?.name }}. A pessoa passa a ver a página "Minha conta" e a lançar as compras dela. Você
        também pode se escolher: financeiro e morador ao mesmo tempo.
      </p>
      <div class="field">
        <label for="link-account">Conta</label>
        <Select v-model="linkUserId" input-id="link-account" :options="memberOptions" option-label="label" option-value="value" placeholder="Escolha uma conta" fluid />
        <small>Só aparecem contas que já têm acesso à casa. Para alguém novo, use "Convidar".</small>
      </div>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="linkDialog = false" />
      <Button label="Vincular" :loading="busy" :disabled="!linkUserId" @click="saveLink" />
    </template>
  </Dialog>

  <Dialog v-model:visible="inviteDialog" modal :header="invite?.resident ? `Convite para ${invite.resident.name}` : 'Convite para a casa'" :style="{ width: '32rem' }">
    <div v-if="invite" class="form-grid">
      <p v-if="invite.resident" class="muted">
        Mande este link para {{ invite.resident.name }}. Com ele, a pessoa cria a conta e vê só a parte dela: quanto deve, o histórico e as
        compras que lançar. Vale até {{ formatDateTime(invite.expiresAt) }} e funciona uma vez.
      </p>
      <p v-else class="muted">
        Link para uma pessoa entrar na casa. Ela fica aguardando, sem ver nada, até você ligar a conta dela a um morador em "Vincular conta".
        Vale até {{ formatDateTime(invite.expiresAt) }} e funciona uma vez.
      </p>
      <InputText :model-value="invite.url" readonly fluid aria-label="Link do convite" @focus="($event.target as HTMLInputElement).select()" />
      <div class="actions">
        <Button :label="copied ? 'Copiado' : 'Copiar link'" :icon="copied ? 'pi pi-check' : 'pi pi-copy'" @click="copyInvite" />
        <a :href="whatsAppUrl" target="_blank" rel="noopener" class="p-button p-button-secondary p-button-outlined whatsapp-link">
          <i class="pi pi-whatsapp" aria-hidden="true" /> Enviar no WhatsApp
        </a>
      </div>
    </div>
  </Dialog>

  <Dialog v-model:visible="dialog" modal :header="editing ? `Editar ${editing.name}` : 'Novo morador'" :style="{ width: '28rem' }">
    <form class="form-grid" @submit.prevent="save">
      <div class="field">
        <label for="resident-name">Nome ou apelido</label>
        <InputText id="resident-name" v-model="form.name" autofocus />
      </div>
      <div class="field">
        <label for="resident-statement">Nome no extrato</label>
        <InputText id="resident-statement" v-model="form.statementName" placeholder="Opcional" />
        <small>Como o banco mostra o Pix dessa pessoa, para reconhecer o pagamento. Ex.: MARIA S OLIVEIRA.</small>
      </div>
    </form>
    <template #footer>
      <Button label="Cancelar" text @click="dialog = false" />
      <Button label="Salvar" :loading="busy" :disabled="!form.name.trim()" @click="save" />
    </template>
  </Dialog>
</template>

<style scoped>
.waiting {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 0.35rem 0.75rem;
  margin-bottom: 1rem;
  padding: 0.6rem 0.85rem;
  border-radius: var(--radius-control);
  background: var(--jabuticaba-soft);
}

.access {
  display: inline-flex;
  align-items: center;
  gap: 0.25rem;
  flex-wrap: wrap;
}

.whatsapp-link {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
  text-decoration: none;
}
</style>
