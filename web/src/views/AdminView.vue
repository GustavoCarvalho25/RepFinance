<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Dialog from 'primevue/dialog'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'
import Tabs from 'primevue/tabs'
import TabList from 'primevue/tablist'
import Tab from 'primevue/tab'
import TabPanels from 'primevue/tabpanels'
import TabPanel from 'primevue/tabpanel'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import { adminApi, type AdminHouse, type AdminMonth, type AdminOverview, type AdminUser } from '../api/admin'
import DivoLogo from '../components/brand/DivoLogo.vue'
import ColumnFilter from '../components/ColumnFilter.vue'
import { useAction } from '../composables/useAction'
import { useTableFilters } from '../composables/useTableFilters'
import { useSession } from '../stores/session'
import type { HouseRole } from '../types/api'
import { formatCurrency, formatDateTime, formatMonth, statusLabels as monthStatusLabels } from '../utils/format'

/** Every account and every house of the platform: approvals, blocks, members. Platform admins only. */
const session = useSession()
const router = useRouter()
const confirm = useConfirm()
const toast = useToast()
const { busy, run } = useAction()

const overview = ref<AdminOverview | null>(null)
const users = ref<AdminUser[]>([])
const houses = ref<AdminHouse[]>([])

onMounted(load)

async function load() {
  await run(async () => {
    const [o, u, h] = await Promise.all([adminApi.overview(), adminApi.users(), adminApi.houses()])
    overview.value = o
    users.value = u
    houses.value = h
  })
}

const statusLabels: Record<AdminUser['status'], { label: string; severity: 'warn' | 'success' | 'danger' }> = {
  Pending: { label: 'Aguardando', severity: 'warn' },
  Active: { label: 'Ativa', severity: 'success' },
  Blocked: { label: 'Bloqueada', severity: 'danger' },
}
const roleLabels: Record<HouseRole, string> = { Treasurer: 'Financeiro', Resident: 'Morador', Guest: 'Convidado' }

function replaceUser(updated: AdminUser | undefined) {
  if (updated) users.value = users.value.map((u) => (u.id === updated.id ? updated : u))
}

async function approve(user: AdminUser) {
  replaceUser(await run(() => adminApi.approve(user.id), `${user.name} liberado`))
  overview.value = (await run(adminApi.overview)) ?? overview.value
}

function block(user: AdminUser) {
  confirm.require({
    header: `Bloquear ${user.name}`,
    message: 'A pessoa perde o acesso na hora, em todas as casas. Dá para liberar de novo depois.',
    acceptProps: { label: 'Bloquear', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      replaceUser(await run(() => adminApi.block(user.id), `${user.name} bloqueado`))
      overview.value = (await run(adminApi.overview)) ?? overview.value
    },
  })
}

async function copyResetLink(user: AdminUser) {
  const result = await run(() => adminApi.resetLink(user.id))
  if (!result) return
  await navigator.clipboard.writeText(result.link)
  toast.add({ severity: 'success', summary: 'Link copiado', detail: `Mande para ${user.name}: vale por 2 horas.`, life: 5000 })
}

async function toggleAdmin(user: AdminUser) {
  replaceUser(
    await run(
      () => adminApi.setPlatformAdmin(user.id, !user.isPlatformAdmin),
      user.isPlatformAdmin ? `${user.name} não é mais admin` : `${user.name} agora é admin`,
    ),
  )
}

const userFilters = useTableFilters('name', 'email', '_status', '_houses')
const userRows = computed(() =>
  users.value.map((u) => ({
    ...u,
    _status: statusLabels[u.status].label,
    _houses: u.houses.map((h) => h.houseName).join(', '),
  })),
)

// ---------- houses ----------

const houseFilters = useTableFilters('name', '_members')
const houseRows = computed(() => houses.value.map((h) => ({ ...h, _members: h.members.map((m) => m.name).join(', ') })))

function openHouse(house: AdminHouse) {
  router.push({ name: 'dashboard', params: { houseId: house.id } })
}

function replaceHouse(updated: AdminHouse | undefined) {
  if (updated) houses.value = houses.value.map((h) => (h.id === updated.id ? updated : h))
}

const memberDialog = ref(false)
const memberHouse = ref<AdminHouse | null>(null)
const memberForm = ref<{ email: string; role: HouseRole }>({ email: '', role: 'Treasurer' })
const roleOptions = [
  { label: 'Financeiro', value: 'Treasurer' },
  { label: 'Morador', value: 'Resident' },
]
const activeEmails = computed(() => users.value.filter((u) => u.status === 'Active').map((u) => ({ label: `${u.name} (${u.email})`, value: u.email })))

function addMember(house: AdminHouse) {
  memberHouse.value = house
  memberForm.value = { email: '', role: 'Treasurer' }
  memberDialog.value = true
}

async function saveMember() {
  const house = memberHouse.value
  if (!house || !memberForm.value.email) return
  const updated = await run(() => adminApi.addMember(house.id, memberForm.value.email, memberForm.value.role), 'Pessoa adicionada à casa')
  if (updated) {
    replaceHouse(updated)
    memberDialog.value = false
    users.value = (await run(adminApi.users)) ?? users.value
    await session.load() // the admin may have put themselves in a house
  }
}

// ---------- months of a house (also the deleted ones) ----------

const monthsDialog = ref(false)
const monthsHouse = ref<AdminHouse | null>(null)
const months = ref<AdminMonth[]>([])

async function openMonths(house: AdminHouse) {
  monthsHouse.value = house
  months.value = (await run(() => adminApi.months(house.id))) ?? []
  monthsDialog.value = true
}

async function restoreMonth(month: AdminMonth) {
  const house = monthsHouse.value
  if (!house) return
  months.value = (await run(() => adminApi.restoreMonth(house.id, month.id), `${formatMonth(month.referenceMonth)} recuperado`)) ?? months.value
}

function eraseMonth(month: AdminMonth) {
  const house = monthsHouse.value
  if (!house) return
  confirm.require({
    header: `Apagar ${formatMonth(month.referenceMonth)} de vez`,
    message: 'Despesas, pagamentos e valores deste mês serão apagados do banco. Não dá para desfazer.',
    acceptProps: { label: 'Apagar de vez', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      months.value = (await run(() => adminApi.eraseMonth(house.id, month.id), `${formatMonth(month.referenceMonth)} apagado`)) ?? months.value
    },
  })
}

async function toggleLegacyImport(house: AdminHouse, on: boolean) {
  const message = on ? `${house.name} pode importar a planilha antiga` : `${house.name} volta a importar só pelo modelo`
  replaceHouse(await run(() => adminApi.setFeatures(house.id, { legacySpreadsheetImport: on }), message))
}

function removeMember(house: AdminHouse, userId: string, name: string) {
  confirm.require({
    header: `Tirar ${name} de ${house.name}`,
    message: 'A pessoa deixa de ver esta casa. A conta continua existindo.',
    acceptProps: { label: 'Tirar da casa', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      replaceHouse(await run(() => adminApi.removeMember(house.id, userId), `${name} saiu de ${house.name}`))
      users.value = (await run(adminApi.users)) ?? users.value
    },
  })
}
</script>

<template>
  <main class="admin-page">
    <header class="admin-header">
      <div class="admin-brand">
        <DivoLogo class="admin-logo" />
        <span>admin</span>
      </div>
      <RouterLink :to="{ name: 'houses' }" class="back">Voltar para as casas</RouterLink>
    </header>

    <dl v-if="overview" class="admin-stats">
      <div><dt>Casas</dt><dd>{{ overview.houses }}</dd></div>
      <div><dt>Contas</dt><dd>{{ overview.users }}</dd></div>
      <div :class="{ attention: overview.pendingUsers > 0 }"><dt>Aguardando liberação</dt><dd>{{ overview.pendingUsers }}</dd></div>
      <div><dt>Bloqueadas</dt><dd>{{ overview.blockedUsers }}</dd></div>
    </dl>

    <Tabs value="users" class="panel">
      <TabList>
        <Tab value="users">Contas</Tab>
        <Tab value="houses">Casas</Tab>
      </TabList>
      <TabPanels>
        <TabPanel value="users">
          <DataTable :value="userRows" data-key="id" size="small" paginator :rows="20" v-model:filters="userFilters" filter-display="row">
            <template #empty>Nenhuma conta.</template>
            <Column field="name" header="Nome" filter-field="name" :show-filter-menu="false">
              <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
              <template #body="{ data }">
                {{ data.name }}
                <Tag v-if="data.isPlatformAdmin" value="admin" severity="contrast" class="admin-tag" />
              </template>
            </Column>
            <Column field="email" header="E-mail" filter-field="email" :show-filter-menu="false">
              <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            </Column>
            <Column header="Situação" filter-field="_status" :show-filter-menu="false">
              <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
              <template #body="{ data }">
                <Tag :value="statusLabels[data.status as AdminUser['status']].label" :severity="statusLabels[data.status as AdminUser['status']].severity" />
              </template>
            </Column>
            <Column header="Casas" filter-field="_houses" :show-filter-menu="false">
              <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
              <template #body="{ data }">
                <span v-if="!data.houses.length" class="muted">nenhuma</span>
                <span v-for="h in (data as AdminUser).houses" :key="h.houseId" class="chip">{{ h.houseName }} <span class="muted">({{ roleLabels[h.role] }})</span></span>
              </template>
            </Column>
            <Column header="Criada em">
              <template #body="{ data }">{{ formatDateTime(data.createdAt) }}</template>
            </Column>
            <Column header-style="width: 22rem">
              <template #body="{ data }">
                <template v-if="data.id !== session.me?.id">
                  <Button v-if="data.status !== 'Active'" label="Liberar" size="small" :loading="busy" @click="approve(data)" />
                  <Button v-else label="Bloquear" size="small" severity="danger" text @click="block(data)" />
                  <Button :label="data.isPlatformAdmin ? 'Tirar admin' : 'Tornar admin'" size="small" severity="secondary" text @click="toggleAdmin(data)" />
                  <Button label="Link de nova senha" size="small" severity="secondary" text @click="copyResetLink(data)" />
                </template>
                <span v-else class="muted">você</span>
              </template>
            </Column>
          </DataTable>
        </TabPanel>

        <TabPanel value="houses">
          <DataTable :value="houseRows" data-key="id" size="small" paginator :rows="20" v-model:filters="houseFilters" filter-display="row">
            <template #empty>Nenhuma casa ainda.</template>
            <Column field="name" header="Casa" filter-field="name" :show-filter-menu="false">
              <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            </Column>
            <Column header="Pessoas com acesso" filter-field="_members" :show-filter-menu="false">
              <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
              <template #body="{ data }">
                <span v-for="m in (data as AdminHouse).members" :key="m.userId" class="chip">
                  {{ m.name }} <span class="muted">({{ roleLabels[m.role] }})</span>
                  <button type="button" class="chip-remove" :aria-label="`Tirar ${m.name} da casa`" @click.stop="removeMember(data, m.userId, m.name)">
                    <i class="pi pi-times" aria-hidden="true" />
                  </button>
                </span>
              </template>
            </Column>
            <Column header="Moradores" class="col-money">
              <template #body="{ data }">{{ data.residents }}</template>
            </Column>
            <Column header="Meses" class="col-money">
              <template #body="{ data }">{{ data.months }}</template>
            </Column>
            <Column header="Último mês">
              <template #body="{ data }">{{ data.latestMonth ? formatMonth(data.latestMonth) : '—' }}</template>
            </Column>
            <Column header="Planilha antiga">
              <template #body="{ data }">
                <ToggleSwitch
                  :model-value="data.legacySpreadsheetImport"
                  :disabled="busy"
                  :aria-label="`Importador da planilha antiga (VaiDaNada) em ${data.name}`"
                  v-tooltip.top="'Importador da planilha no formato antigo da VaiDaNada'"
                  @update:model-value="(on: boolean) => toggleLegacyImport(data, on)"
                />
              </template>
            </Column>
            <Column header-style="width: 18rem">
              <template #body="{ data }">
                <Button label="Meses" size="small" severity="secondary" text @click="openMonths(data)" />
                <Button label="Adicionar pessoa" size="small" severity="secondary" text @click="addMember(data)" />
                <Button label="Abrir" size="small" text @click="openHouse(data)" />
              </template>
            </Column>
          </DataTable>
        </TabPanel>
      </TabPanels>
    </Tabs>

    <Dialog v-model:visible="monthsDialog" modal :header="monthsHouse ? `Meses de ${monthsHouse.name}` : 'Meses'" :style="{ width: 'min(46rem, 95vw)' }">
      <p class="muted months-intro">Inclui os meses que os financeiros excluíram: eles somem das telas da casa até você recuperar.</p>
      <DataTable :value="months" data-key="id" size="small" scrollable scroll-height="55vh">
        <template #empty>Nenhum mês nesta casa.</template>
        <Column header="Mês">
          <template #body="{ data }">{{ formatMonth(data.referenceMonth) }}</template>
        </Column>
        <Column header="Situação">
          <template #body="{ data }">
            <Tag v-if="data.deletedAt" value="Excluído" severity="danger" />
            <span v-else>{{ monthStatusLabels[data.status as AdminMonth['status']] }}</span>
            <small v-if="data.deletedAt" class="muted deleted-note">{{ formatDateTime(data.deletedAt) }}{{ data.deletedBy ? `, por ${data.deletedBy}` : '' }}</small>
          </template>
        </Column>
        <Column header="Moradores" class="col-money">
          <template #body="{ data }">{{ data.residentCount }}</template>
        </Column>
        <Column header="Total" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.totalExpenses) }}</template>
        </Column>
        <Column header-style="width: 12rem">
          <template #body="{ data }">
            <Button v-if="data.deletedAt" label="Recuperar" size="small" text @click="restoreMonth(data)" />
            <Button label="Apagar de vez" size="small" text severity="danger" @click="eraseMonth(data)" />
          </template>
        </Column>
      </DataTable>
    </Dialog>

    <Dialog v-model:visible="memberDialog" modal :header="memberHouse ? `Adicionar a ${memberHouse.name}` : 'Adicionar pessoa'" :style="{ width: '28rem' }">
      <form class="form-grid" @submit.prevent="saveMember">
        <p class="muted">A pessoa precisa ter uma conta ativa. Ela passa a ver esta casa no próximo acesso.</p>
        <div class="field">
          <label for="member-email">Conta</label>
          <Select v-model="memberForm.email" input-id="member-email" :options="activeEmails" option-label="label" option-value="value" filter placeholder="Escolha uma conta" fluid />
        </div>
        <div class="field">
          <label for="member-role">Papel</label>
          <Select v-model="memberForm.role" input-id="member-role" :options="roleOptions" option-label="label" option-value="value" fluid />
        </div>
      </form>
      <template #footer>
        <Button label="Cancelar" text @click="memberDialog = false" />
        <Button label="Adicionar" :loading="busy" :disabled="!memberForm.email" @click="saveMember" />
      </template>
    </Dialog>
  </main>
</template>

<style scoped>
.admin-page {
  max-width: 1200px;
  margin: 0 auto;
  padding: 2rem 1.5rem 4rem;
}

.admin-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 1.5rem;
}

.back {
  font-size: 0.93rem;
}

.admin-stats {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  margin: 0 0 1.25rem;
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius-panel);
}

.admin-stats > div {
  padding: 1rem 1.25rem;
  border-left: 1px solid var(--line);
}

.admin-stats > div:first-child {
  border-left: 0;
}

.admin-stats dt {
  font-size: 0.85rem;
  color: var(--ink-soft);
}

.admin-stats dd {
  margin: 0.15rem 0 0;
  font-family: var(--font-display);
  font-size: 1.6rem;
  font-weight: 650;
}

.admin-stats .attention dd {
  color: var(--owing);
}

.admin-tag {
  margin-left: 0.35rem;
}

.months-intro {
  margin-bottom: 0.75rem;
}

.deleted-note {
  display: block;
}

.chip {
  display: inline-flex;
  align-items: center;
  gap: 0.3rem;
  padding: 0.1rem 0.4rem 0.1rem 0.6rem;
  margin: 0.1rem 0.25rem 0.1rem 0;
  border-radius: 999px;
  background: var(--paper);
  font-size: 0.86rem;
}

.chip-remove {
  border: 0;
  background: none;
  color: var(--ink-soft);
  cursor: pointer;
  padding: 0.15rem 0.3rem;
  border-radius: 50%;
}

.chip-remove:hover {
  color: var(--owing);
}

@media (max-width: 640px) {
  .admin-page {
    padding: 1rem 0.75rem 3rem;
  }

  .admin-stats {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .admin-stats > div:nth-child(3) {
    border-left: 0;
  }
}
</style>
