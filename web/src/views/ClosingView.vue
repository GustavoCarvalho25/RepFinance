<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import DataTable, { type DataTableCellEditCompleteEvent } from 'primevue/datatable'
import Column from 'primevue/column'
import Select from 'primevue/select'
import InputText from 'primevue/inputtext'
import InputNumber from 'primevue/inputnumber'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import StatusTag from '../components/StatusTag.vue'
import MonthSwitcher from '../components/MonthSwitcher.vue'
import OpenMonthDialog from '../components/OpenMonthDialog.vue'
import PendingBillDialog from '../components/PendingBillDialog.vue'
import ImportStatementDialog from '../components/ImportStatementDialog.vue'
import ExportSpreadsheetDialog from '../components/ExportSpreadsheetDialog.vue'
import { purchasesApi } from '../api/portal'
import Dialog from 'primevue/dialog'
import WhatsAppDialog from '../components/WhatsAppDialog.vue'
import { billingPeriodsApi, type ExpenseInput } from '../api/billingPeriods'
import { residentsApi, roomsApi } from '../api/settings'
import ColumnFilter from '../components/ColumnFilter.vue'
import { useTableFilters } from '../composables/useTableFilters'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import type { AdjustmentType, BillingPeriod, BillsSplitRule, Expense, ExpenseCategory, Occupancy, PendingExpense, Purchase, RentSplitRule, Resident, Room } from '../types/api'
import { adjustmentLabels, categoryLabels, categoryOptions, formatCurrency, formatDate, formatMonth, monthName } from '../utils/format'

const props = defineProps<{ month?: string }>()
const router = useRouter()
const confirm = useConfirm()
const toast = useToast()
const { busy, run } = useAction()
const { months, loaded, load: loadMonths, latest, nextToOpen } = useMonths()

const period = ref<BillingPeriod | null>(null)
const residents = ref<Resident[]>([])
const rooms = ref<Room[]>([])

const openDialog = ref(false)
const pendingDialog = ref(false)
const pendingBill = ref<PendingExpense | null>(null)
const importDialog = ref(false)
const whatsAppDialog = ref(false)
const exportDialog = ref(false)

const isOpen = computed(() => period.value?.status === 'Open')

/** Bills residents paid out of their own pocket: already discounted from their rent (an advance of it). */
const advances = computed(() => (period.value?.statements ?? []).reduce((sum, s) => sum + s.reimbursements, 0))
/** Rent view, as in the spreadsheet: what lands in the account plus what was advanced. */
const collected = computed(() => (period.value?.totalDue ?? 0) + advances.value)
const month = computed(() => period.value?.referenceMonth ?? '')

onMounted(async () => {
  await run(async () => {
    const [, residentList, roomList] = await Promise.all([loadMonths(), residentsApi.list(), roomsApi.list()])
    residents.value = residentList
    rooms.value = roomList
  })
  await showMonth(props.month)
  await loadPurchases()
})

watch(() => props.month, (value) => showMonth(value))

async function showMonth(requested?: string) {
  // "||": the router gives an empty string (not undefined) for the optional :month when it is missing
  const target = requested || latest('Open')?.referenceMonth || months.value[0]?.referenceMonth
  if (!target) {
    period.value = null
    return
  }
  period.value = (await run(() => billingPeriodsApi.get(target))) ?? null
}

function switchMonth(value: string) {
  router.push({ name: 'closing', params: { month: value } })
}

async function onOpened(opened: BillingPeriod) {
  await loadMonths()
  switchMonth(opened.referenceMonth)
}

function replace(updated: BillingPeriod | undefined) {
  if (updated) period.value = updated
}

// ---------- expenses ----------

const residentOptions = computed(() => [
  { value: null, label: 'Conta da rep' },
  ...(period.value?.occupancies ?? []).map((o) => ({ value: o.residentId, label: o.residentName })),
])

function toInput(expense: Expense): ExpenseInput {
  return {
    category: expense.category,
    description: expense.description,
    amount: expense.amount,
    paidByResidentId: expense.paidByResidentId,
  }
}

async function onCellEditComplete(event: DataTableCellEditCompleteEvent) {
  const expense = event.data as Expense
  const field = event.field as keyof ExpenseInput
  const original = period.value?.expenses.find((e) => e.id === expense.id)
  if (!original || original[field as keyof Expense] === event.newValue) return

  const input = { ...toInput(original), [field]: event.newValue } as ExpenseInput
  const updated = await run(() => billingPeriodsApi.updateExpense(month.value, expense.id, input))
  if (updated) replace(updated)
  else await showMonth(month.value) // undo the local edit
}

const newExpense = ref<{ category: ExpenseCategory; description: string; amount: number | null; paidByResidentId: string | null }>({
  category: 'Groceries',
  description: '',
  amount: null,
  paidByResidentId: null,
})

async function addExpense() {
  const { amount, ...rest } = newExpense.value
  if (!amount || !rest.description.trim()) return
  const updated = await run(() => billingPeriodsApi.addExpense(month.value, { ...rest, amount }), 'Despesa lançada')
  if (updated) {
    replace(updated)
    newExpense.value = { ...newExpense.value, description: '', amount: null, paidByResidentId: null }
  }
}

function removeExpense(expense: Expense) {
  confirm.require({
    header: 'Remover despesa',
    message: `Remover "${expense.description}" (${formatCurrency(expense.amount)})?`,
    acceptProps: { label: 'Remover', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      replace(await run(() => billingPeriodsApi.removeExpense(month.value, expense.id), 'Despesa removida'))
      // A purchase sent by a resident stays in the grid below, out of the expenses, ready to come back
      if (expense.source === 'Resident') await loadPurchases()
    },
  })
}

function fillPending(bill: PendingExpense) {
  pendingBill.value = bill
  pendingDialog.value = true
}

function dismissPending(bill: PendingExpense) {
  confirm.require({
    header: 'A conta não veio?',
    message: `${bill.description} deixa de ser esperada só neste mês. Nos próximos ela volta a aparecer.`,
    acceptProps: { label: 'Não veio este mês' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => replace(await run(() => billingPeriodsApi.dismissPending(month.value, bill.recurringExpenseId))),
  })
}

const sourceLabels = { Manual: 'Digitada', Recurring: 'Conta fixa', BankStatement: 'Extrato', Resident: 'Morador' } as const

// ---------- residents of the month ----------

const assignment = ref<{ residentId: string | null; roomId: string | null }>({ residentId: null, roomId: null })

const unassignedResidents = computed(() =>
  residents.value.filter((r) => r.isActive && !period.value?.occupancies.some((o) => o.residentId === r.id)),
)

async function assign() {
  const { residentId, roomId } = assignment.value
  if (!residentId || !roomId) return
  const updated = await run(() => billingPeriodsApi.assignResident(month.value, residentId, roomId))
  if (updated) {
    replace(updated)
    assignment.value = { residentId: null, roomId: assignment.value.roomId }
  }
}

async function unassign(residentId: string) {
  replace(await run(() => billingPeriodsApi.unassignResident(month.value, residentId)))
}

// ---------- adjustments ----------

const adjustmentTypes = (Object.keys(adjustmentLabels) as AdjustmentType[]).map((value) => ({ value, label: adjustmentLabels[value] }))
const newAdjustment = ref<{ residentId: string | null; type: AdjustmentType; amount: number | null; reason: string }>({
  residentId: null,
  type: 'Discount',
  amount: null,
  reason: '',
})

async function addAdjustment() {
  const { residentId, amount, type, reason } = newAdjustment.value
  if (!residentId || !amount || !reason.trim()) return
  const updated = await run(() => billingPeriodsApi.addAdjustment(month.value, { residentId, amount, type, reason }), 'Ajuste lançado')
  if (updated) {
    replace(updated)
    newAdjustment.value = { residentId: null, type, amount: null, reason: '' }
  }
}

async function removeAdjustment(id: string) {
  replace(await run(() => billingPeriodsApi.removeAdjustment(month.value, id)))
}

// ---------- rules ----------

const rules = ref<{ sharedAreaPercent: number; kittyPerResident: number; rentRule: RentSplitRule; billsRule: BillsSplitRule }>({
  sharedAreaPercent: 50,
  kittyPerResident: 10,
  rentRule: 'RoomScore',
  billsRule: 'Equal',
})
watch(period, (value) => {
  if (value)
    rules.value = {
      sharedAreaPercent: value.sharedAreaPercent,
      kittyPerResident: value.kittyPerResident,
      rentRule: value.rentRule,
      billsRule: value.billsRule,
    }
})

const rentRuleOptions: { value: RentSplitRule; label: string; hint: string }[] = [
  { value: 'RoomScore', label: 'Nota do quarto', hint: 'Uma parte igual para todos (áreas comuns) e o resto pela nota de cada quarto.' },
  { value: 'Equal', label: 'Igual para todos', hint: 'O aluguel dividido igualmente.' },
  { value: 'Fixed', label: 'Valor fixo por pessoa', hint: 'Cada um paga um valor combinado, não importa o valor do aluguel.' },
  { value: 'Weight', label: 'Por peso', hint: 'Cada um tem um peso (por exemplo, 30 para o quarto maior) e o aluguel é dividido na proporção.' },
]
const billsRuleOptions: { value: BillsSplitRule; label: string; hint: string }[] = [
  { value: 'Equal', label: 'Igual para todos', hint: 'Luz, água, internet e compras divididas igualmente.' },
  { value: 'Weight', label: 'Por peso', hint: 'Pelos mesmos pesos do aluguel.' },
  { value: 'Included', label: 'Inclusas no aluguel', hint: 'Ninguém paga as contas à parte: a casa cobre.' },
]
const rentHint = computed(() => rentRuleOptions.find((o) => o.value === rules.value.rentRule)?.hint ?? '')
const billsHint = computed(() => billsRuleOptions.find((o) => o.value === rules.value.billsRule)?.hint ?? '')

/** Which per-resident value the saved rules need (the table shows the matching column). */
const needsFixed = computed(() => period.value?.rentRule === 'Fixed')
const needsWeight = computed(() => period.value?.rentRule === 'Weight' || period.value?.billsRule === 'Weight')
const usesScore = computed(() => period.value?.rentRule === 'RoomScore')

async function saveRules() {
  replace(await run(() => billingPeriodsApi.updateSettings(month.value, { ...rules.value }), 'Regras salvas'))
}

/** "R$ 1.200,50" → 1200.5; empty → null (the InputNumber's blur event gives the formatted text). */
function fromInput(text: string): number | null {
  const clean = text.replace(/[^\d,-]/g, '').replace(',', '.')
  const value = Number(clean)
  return clean === '' || Number.isNaN(value) ? null : value
}

/** Saves one resident's fixed amount or weight as soon as the field is left. */
async function saveSplit(occupancy: Occupancy, field: 'fixedAmount' | 'weight', value: number | null) {
  if (value === occupancy[field]) return
  const fixedAmount = field === 'fixedAmount' ? value : occupancy.fixedAmount
  const weight = field === 'weight' ? value : occupancy.weight
  replace(await run(() => billingPeriodsApi.setOccupancySplit(month.value, occupancy.residentId, fixedAmount, weight)))
}

// ---------- publish ----------

function publish() {
  const p = period.value
  if (!p) return
  confirm.require({
    header: `Publicar ${formatMonth(p.referenceMonth)}`,
    message: 'Os valores ficam congelados e a mensagem para o grupo fica pronta. Dá para reabrir enquanto ninguém tiver pago.',
    acceptProps: { label: 'Publicar' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      const updated = await run(() => billingPeriodsApi.publish(p.referenceMonth), `${formatMonth(p.referenceMonth)} publicado`)
      if (updated) {
        replace(updated)
        await loadMonths()
        whatsAppDialog.value = true
      }
    },
  })
}

function reopen() {
  const p = period.value
  if (!p) return
  confirm.require({
    header: `Reabrir ${formatMonth(p.referenceMonth)}`,
    message: p.status === 'Closed' ? 'O mês volta para a conferência. Os pagamentos continuam registrados.' : 'Os valores voltam a ser editáveis e serão recalculados ao publicar de novo.',
    acceptProps: { label: 'Reabrir', severity: 'secondary' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      replace(await run(() => billingPeriodsApi.reopen(p.referenceMonth), `${formatMonth(p.referenceMonth)} reaberto`))
      await loadMonths()
    },
  })
}

// ---------- purchases sent by residents ----------

const purchases = ref<Purchase[]>([])

async function loadPurchases() {
  purchases.value = (await run(purchasesApi.list)) ?? []
}

/** This month's purchases, plus the ones waiting for the next month to open. */
const monthPurchases = computed(() =>
  purchases.value.filter((p) => p.month === month.value || p.status === 'Pending' || (p.status === 'Removed' && p.month === month.value)),
)

/** A waiting or removed purchase can go into this month while it is open and the resident is part of it. */
function canInclude(purchase: Purchase) {
  return (
    isOpen.value &&
    purchase.status !== 'Included' &&
    (period.value?.occupancies ?? []).some((o) => o.residentId === purchase.residentId)
  )
}

async function includePurchase(purchase: Purchase) {
  const included = await run(() => purchasesApi.include(purchase.id, month.value), `${purchase.description} voltou para as despesas`)
  if (!included) return
  await loadPurchases()
  await showMonth(month.value)
}

const removeDialog = ref(false)
const removing = ref<Purchase | null>(null)
const removalReason = ref('')

function askRemove(purchase: Purchase) {
  removing.value = purchase
  removalReason.value = ''
  removeDialog.value = true
}

async function confirmRemove() {
  const purchase = removing.value
  if (!purchase) return
  const removed = await run(() => purchasesApi.remove(purchase.id, removalReason.value.trim() || null), 'Compra removida')
  if (!removed) return
  removeDialog.value = false
  await loadPurchases()
  await showMonth(month.value)
}

/** Throws the open month away, e.g. to open it again after registering the recurring bills. */
function deleteMonth() {
  const p = period.value
  if (!p) return
  confirm.require({
    header: `Excluir ${formatMonth(p.referenceMonth)}`,
    message: 'O mês some de todas as telas da casa (fechamento, conferência, painel, histórico). Nada é apagado de verdade: o admin da plataforma consegue recuperar.',
    acceptProps: { label: 'Excluir mês', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      const ok = await run(() => billingPeriodsApi.remove(p.referenceMonth).then(() => true), `${formatMonth(p.referenceMonth)} excluído`)
      if (!ok) return
      await loadMonths()
      period.value = null
      router.push({ name: 'closing', params: { month: '' } })
      await showMonth()
    },
  })
}

/** Recurring bills registered after the month was opened. */
async function bringRecurring() {
  const p = period.value
  if (!p) return
  const before = p.expenses.length + p.pendingExpenses.length
  const updated = await run(() => billingPeriodsApi.bringRecurring(p.referenceMonth))
  if (!updated) return
  const added = updated.expenses.length + updated.pendingExpenses.length - before
  replace(updated)
  toast.add({
    severity: added > 0 ? 'success' : 'info',
    summary: added > 0 ? `${added} conta(s) fixa(s) trazida(s)` : 'Todas as contas fixas já estão no mês',
    life: 3000,
  })
}

// ---------- column filters (by the text each cell shows) ----------

const expenseFilters = useTableFilters('description', '_category', '_payer', '_source', '_amount')
const expenseRows = computed(() =>
  (period.value?.expenses ?? []).map((e) => ({
    ...e,
    _category: categoryLabels[e.category],
    _payer: e.paidByResidentName ?? 'Conta da rep',
    _source: sourceLabels[e.source],
    _amount: formatCurrency(e.amount),
  })),
)

const statementFilters = useTableFilters('residentName', 'roomName', '_subtotal', '_amount')
const statementRows = computed(() =>
  (period.value?.statements ?? []).map((st) => ({
    ...st,
    _subtotal: formatCurrency(st.rentSubtotal),
    _amount: st.amountDue >= 0 ? formatCurrency(st.amountDue) : `recebe ${formatCurrency(-st.amountDue)}`,
  })),
)

const occupancyFilters = useTableFilters('residentName', 'roomName', '_score')
const occupancyRows = computed(() => (period.value?.occupancies ?? []).map((o) => ({ ...o, _score: String(o.roomScore) })))

const adjustmentFilters = useTableFilters('residentName', '_type', 'reason', '_amount')
const adjustmentRows = computed(() =>
  (period.value?.adjustments ?? []).map((a) => ({ ...a, _type: adjustmentLabels[a.type], _amount: formatCurrency(a.amount) })),
)

</script>

<template>
  <section v-if="loaded && !period && months.length === 0" class="panel empty">
    <h2>Nenhum mês aberto ainda</h2>
    <p>Cadastre moradores e quartos em Configurações e depois abra o primeiro mês.</p>
    <Button label="Abrir mês" icon="pi pi-plus" @click="openDialog = true" />
  </section>

  <template v-else-if="period">
    <header class="page-header">
      <div>
        <h1>Fechamento de {{ monthName(period.referenceMonth) }}</h1>
        <p>
          <StatusTag :status="period.status" hint />
          <span v-if="isOpen"> Despesas de {{ formatMonth(period.referenceMonth) }}. Edite qualquer valor clicando nele.</span>
        </p>
      </div>
      <div class="actions">
        <MonthSwitcher :months="months" :model-value="period.referenceMonth" @update:model-value="switchMonth" />
        <Button label="Exportar" icon="pi pi-file-excel" severity="secondary" text @click="exportDialog = true" />
        <Button label="Excluir mês" icon="pi pi-trash" severity="danger" text @click="deleteMonth" />
        <Button label="Abrir mês" icon="pi pi-plus" severity="secondary" outlined @click="openDialog = true" />
      </div>
    </header>

    <Message v-if="period.pendingExpenses.length" severity="warn" :closable="false" class="pending">
      <div class="pending-list">
        <strong>{{ period.pendingExpenses.length }} conta(s) esperando o valor do mês</strong>
        <div v-for="bill in period.pendingExpenses" :key="bill.recurringExpenseId" class="pending-row">
          <span>{{ bill.description }} <span class="muted">({{ categoryLabels[bill.category] }})</span></span>
          <span class="actions">
            <Button label="Preencher" size="small" @click="fillPending(bill)" />
            <Button label="Não veio" size="small" text @click="dismissPending(bill)" />
          </span>
        </div>
      </div>
    </Message>

    <section class="panel">
      <div class="panel-header">
        <h2>Despesas</h2>
        <div class="actions">
          <Button v-if="isOpen" label="Trazer contas fixas" icon="pi pi-replay" severity="secondary" text @click="bringRecurring" />
          <Button v-if="isOpen" label="Lançar do extrato" icon="pi pi-file-import" severity="secondary" text @click="importDialog = true" />
          <Button v-if="isOpen" label="Publicar" icon="pi pi-send" :disabled="period.pendingExpenses.length > 0" @click="publish" />
          <Button v-if="!isOpen" label="Mensagem do grupo" icon="pi pi-whatsapp" severity="secondary" @click="whatsAppDialog = true" />
          <Button v-if="period.status === 'Published'" label="Conferir pagamentos" icon="pi pi-check-square" @click="router.push({ name: 'settlement', params: { month } })" />
          <Button v-if="!isOpen" label="Reabrir" severity="secondary" text @click="reopen" />
        </div>
      </div>

      <DataTable
        :value="expenseRows"
        data-key="id"
        size="small"
        :edit-mode="isOpen ? 'cell' : undefined"
        @cell-edit-complete="onCellEditComplete"
       v-model:filters="expenseFilters" filter-display="row">
        <template #empty>Nenhuma despesa lançada.</template>
        <Column field="description" header="Descrição" filter-field="description" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #editor="{ data, field }">
            <InputText v-model="data[field]" autofocus fluid />
          </template>
        </Column>
        <Column field="category" header="Categoria" filter-field="_category" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ categoryLabels[data.category as ExpenseCategory] }}</template>
          <template #editor="{ data, field }">
            <Select v-model="data[field]" :options="categoryOptions" option-label="label" option-value="value" fluid />
          </template>
        </Column>
        <Column field="paidByResidentId" header="Quem pagou" filter-field="_payer" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ data.paidByResidentName ?? 'Conta da rep' }}</template>
          <template #editor="{ data, field }">
            <Select v-model="data[field]" :options="residentOptions" option-label="label" option-value="value" fluid />
          </template>
        </Column>
        <Column header="Origem" filter-field="_source" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <Tag :value="sourceLabels[data.source as Expense['source']]" severity="secondary" />
          </template>
        </Column>
        <Column field="amount" header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
          <template #editor="{ data, field }">
            <InputNumber v-model="data[field]" mode="currency" currency="BRL" locale="pt-BR" autofocus fluid />
          </template>
        </Column>
        <Column v-if="isOpen" header-style="width: 3rem">
          <template #body="{ data }">
            <Button icon="pi pi-trash" text rounded severity="secondary" aria-label="Remover despesa" @click="removeExpense(data)" />
          </template>
        </Column>
      </DataTable>

      <form v-if="isOpen" class="add-row" @submit.prevent="addExpense">
        <InputText v-model="newExpense.description" placeholder="Nova despesa (ex.: compras do mercado)" aria-label="Descrição" />
        <Select v-model="newExpense.category" :options="categoryOptions" option-label="label" option-value="value" aria-label="Categoria" />
        <Select v-model="newExpense.paidByResidentId" :options="residentOptions" option-label="label" option-value="value" aria-label="Quem pagou" />
        <InputNumber v-model="newExpense.amount" mode="currency" currency="BRL" locale="pt-BR" placeholder="Valor" aria-label="Valor" />
        <Button type="submit" label="Lançar" icon="pi pi-plus" :loading="busy" />
      </form>

      <dl class="totals">
        <div><dt>Aluguel</dt><dd>{{ formatCurrency(period.rent) }}</dd></div>
        <div><dt>Contas e compras</dt><dd>{{ formatCurrency(period.sharedExpenses) }}</dd></div>
        <div><dt>Total</dt><dd>{{ formatCurrency(period.totalExpenses) }}</dd></div>
      </dl>
    </section>

    <section class="panel">
      <div class="panel-header">
        <div>
          <h2>Compras dos moradores</h2>
          <p>
            O que os moradores lançaram no portal. Cada compra é uma despesa acima, paga pelo morador (adiantamento do aluguel). Remover
            aqui tira das despesas e fica registrado com o motivo. Uma compra fora das despesas pode voltar com "Incluir neste mês".
          </p>
        </div>
      </div>
      <DataTable :value="monthPurchases" data-key="id" size="small" paginator :rows="10">
        <template #empty>Nenhuma compra lançada pelos moradores neste mês.</template>
        <Column field="description" header="Compra" />
        <Column field="residentName" header="Morador" />
        <Column header="Valor" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
        </Column>
        <Column header="Data">
          <template #body="{ data }">{{ formatDate(data.purchasedOn) }}</template>
        </Column>
        <Column header="Situação">
          <template #body="{ data }">
            <Tag v-if="data.status === 'Included'" value="Nas despesas" severity="success" />
            <Tag v-else-if="data.status === 'Pending'" :value="canInclude(data) ? 'Esperando' : 'Próximo mês'" severity="warn" />
            <template v-else>
              <Tag value="Fora das despesas" severity="secondary" />
              <small v-if="data.removalReason" class="muted removal-reason">{{ data.removalReason }}</small>
            </template>
          </template>
        </Column>
        <Column header-style="width: 14rem">
          <template #body="{ data }">
            <Button v-if="canInclude(data)" label="Incluir neste mês" icon="pi pi-plus" size="small" text @click="includePurchase(data)" />
            <Button v-if="data.status !== 'Removed' && (data.status === 'Pending' || isOpen)" label="Remover" size="small" text severity="danger" @click="askRemove(data)" />
          </template>
        </Column>
      </DataTable>
    </section>

    <section class="panel">
      <div class="panel-header">
        <div>
          <h2>Quanto cada um paga</h2>
          <p v-if="period.statementsArePreview">Prévia: muda conforme você edita as despesas.</p>
        </div>
      </div>
      <DataTable :value="statementRows" data-key="residentId" size="small" v-model:filters="statementFilters" filter-display="row">
        <template #empty>Coloque moradores nos quartos para ver os valores.</template>
        <Column field="residentName" header="Morador" filter-field="residentName" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column field="roomName" header="Quarto" filter-field="roomName" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column header="Aluguel + contas" class="col-money" filter-field="_subtotal" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatCurrency(data.rentSubtotal) }}</template>
        </Column>
        <Column header="Caixinha" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.kitty) }}</template>
        </Column>
        <Column header="Multas" class="col-money">
          <template #body="{ data }">{{ data.fines ? formatCurrency(data.fines) : '—' }}</template>
        </Column>
        <Column header="Reembolsos e descontos" class="col-money">
          <template #body="{ data }">{{ data.reimbursements + data.discounts ? `− ${formatCurrency(data.reimbursements + data.discounts)}` : '—' }}</template>
        </Column>
        <Column header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <strong v-if="data.amountDue >= 0">{{ formatCurrency(data.amountDue) }}</strong>
            <strong v-else class="is-refund">recebe {{ formatCurrency(-data.amountDue) }}</strong>
          </template>
        </Column>
      </DataTable>
      <dl class="totals">
        <div v-tooltip.top="'Visão do aluguel, como na planilha: o que cada um paga mais o que já adiantou pagando contas da rep.'">
          <dt>Arrecadado</dt><dd>{{ formatCurrency(collected) }}</dd>
        </div>
        <div v-if="advances" v-tooltip.top="'Contas que moradores pagaram do bolso e foram descontadas do aluguel deles.'">
          <dt>Já adiantado</dt><dd class="muted">{{ formatCurrency(advances) }}</dd>
        </div>
        <div><dt>Cai na conta</dt><dd>{{ formatCurrency(period.totalDue) }}</dd></div>
        <div><dt>Sobra</dt><dd :class="collected - period.totalExpenses >= 0 ? 'is-paid' : 'is-owing'">{{ formatCurrency(collected - period.totalExpenses) }}</dd></div>
      </dl>
    </section>

    <div class="grid-2">
      <section class="panel">
        <div class="panel-header"><h2>Moradores do mês</h2></div>
        <DataTable :value="occupancyRows" data-key="residentId" size="small" v-model:filters="occupancyFilters" filter-display="row">
          <template #empty>Ninguém neste mês ainda.</template>
          <Column field="residentName" header="Morador" filter-field="residentName" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
          <Column field="roomName" header="Quarto" filter-field="roomName" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
          <Column v-if="usesScore" header="Nota" class="col-money" filter-field="_score" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ data.roomScore }}</template>
          </Column>
          <Column v-if="needsFixed" header="Valor fixo" class="col-money">
            <template #body="{ data }">
              <InputNumber
                v-if="isOpen"
                :model-value="data.fixedAmount"
                mode="currency"
                currency="BRL"
                locale="pt-BR"
                :min="0"
                placeholder="Informe"
                size="small"
                :input-class="data.fixedAmount === null ? 'missing' : ''"
                :aria-label="`Valor fixo de ${data.residentName}`"
                @blur="(e: { value: string }) => saveSplit(data as Occupancy, 'fixedAmount', fromInput(e.value))"
              />
              <span v-else>{{ data.fixedAmount === null ? '—' : formatCurrency(data.fixedAmount) }}</span>
            </template>
          </Column>
          <Column v-if="needsWeight" header="Peso" class="col-money">
            <template #body="{ data }">
              <InputNumber
                v-if="isOpen"
                :model-value="data.weight"
                :min="0"
                :max-fraction-digits="2"
                locale="pt-BR"
                placeholder="1"
                size="small"
                :aria-label="`Peso de ${data.residentName}`"
                @blur="(e: { value: string }) => saveSplit(data as Occupancy, 'weight', fromInput(e.value))"
              />
              <span v-else>{{ data.weight ?? '—' }}</span>
            </template>
          </Column>
          <Column v-if="isOpen" header-style="width: 3rem">
            <template #body="{ data }">
              <Button icon="pi pi-times" text rounded severity="secondary" aria-label="Tirar do mês" @click="unassign(data.residentId)" />
            </template>
          </Column>
        </DataTable>
        <form v-if="isOpen" class="add-row compact" @submit.prevent="assign">
          <Select v-model="assignment.residentId" :options="unassignedResidents" option-label="name" option-value="id" placeholder="Morador" aria-label="Morador" />
          <Select v-model="assignment.roomId" :options="rooms" option-label="name" option-value="id" placeholder="Quarto" aria-label="Quarto" />
          <Button type="submit" label="Colocar" :disabled="!assignment.residentId || !assignment.roomId" />
        </form>
      </section>

      <section class="panel">
        <div class="panel-header"><h2>Multas e descontos</h2></div>
        <DataTable :value="adjustmentRows" data-key="id" size="small" v-model:filters="adjustmentFilters" filter-display="row">
          <template #empty>Nenhum ajuste neste mês.</template>
          <Column field="residentName" header="Morador" filter-field="residentName" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
          <Column header="Tipo" filter-field="_type" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ adjustmentLabels[data.type as AdjustmentType] }}</template>
          </Column>
          <Column field="reason" header="Motivo" filter-field="reason" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
          <Column header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
            <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
          </Column>
          <Column v-if="isOpen" header-style="width: 3rem">
            <template #body="{ data }">
              <Button icon="pi pi-trash" text rounded severity="secondary" aria-label="Remover ajuste" @click="removeAdjustment(data.id)" />
            </template>
          </Column>
        </DataTable>
        <form v-if="isOpen" class="add-row compact" @submit.prevent="addAdjustment">
          <Select v-model="newAdjustment.residentId" :options="period.occupancies" option-label="residentName" option-value="residentId" placeholder="Morador" aria-label="Morador" />
          <Select v-model="newAdjustment.type" :options="adjustmentTypes" option-label="label" option-value="value" aria-label="Tipo" />
          <InputNumber v-model="newAdjustment.amount" mode="currency" currency="BRL" locale="pt-BR" placeholder="Valor" aria-label="Valor" />
          <InputText v-model="newAdjustment.reason" placeholder="Motivo" aria-label="Motivo" />
          <Button type="submit" label="Lançar" />
        </form>
      </section>
    </div>


    <Dialog v-model:visible="removeDialog" modal :header="removing ? `Remover ${removing.description}` : 'Remover compra'" :style="{ width: '28rem' }">
      <form class="form-grid" @submit.prevent="confirmRemove">
        <p class="muted">A compra sai da conta de {{ removing?.residentName }} e fica registrada como removida. O morador vê o motivo.</p>
        <div class="field">
          <label for="removal-reason">Motivo (opcional)</label>
          <InputText id="removal-reason" v-model="removalReason" placeholder="Ex.: não é gasto da casa" fluid />
        </div>
      </form>
      <template #footer>
        <Button label="Cancelar" text @click="removeDialog = false" />
        <Button label="Remover" severity="danger" :loading="busy" @click="confirmRemove" />
      </template>
    </Dialog>

    <section class="panel">
      <div class="panel-header">
        <div>
          <h2>Regras do rateio</h2>
          <p>Valem só para este mês; o próximo copia daqui ao abrir. Com valor fixo ou peso, informe o de cada um em "Moradores do mês".</p>
        </div>
      </div>
      <form class="add-row compact rules" @submit.prevent="saveRules">
        <div class="field rule">
          <label for="rent-rule">Aluguel</label>
          <Select v-model="rules.rentRule" input-id="rent-rule" :options="rentRuleOptions" option-label="label" option-value="value" :disabled="!isOpen" />
          <small>{{ rentHint }}</small>
        </div>
        <div class="field rule">
          <label for="bills-rule">Contas</label>
          <Select v-model="rules.billsRule" input-id="bills-rule" :options="billsRuleOptions" option-label="label" option-value="value" :disabled="!isOpen" />
          <small>{{ billsHint }}</small>
        </div>
        <div v-if="rules.rentRule === 'RoomScore'" class="field">
          <label for="shared-area">Área comum (dividida igual)</label>
          <InputNumber v-model="rules.sharedAreaPercent" input-id="shared-area" suffix=" %" :min="0" :max="100" :disabled="!isOpen" />
        </div>
        <div class="field">
          <label for="kitty">Caixinha por morador</label>
          <InputNumber v-model="rules.kittyPerResident" input-id="kitty" mode="currency" currency="BRL" locale="pt-BR" :min="0" :disabled="!isOpen" />
        </div>
        <Button v-if="isOpen" type="submit" label="Salvar regras" severity="secondary" />
      </form>
    </section>

    <PendingBillDialog v-model:visible="pendingDialog" :month="month" :bill="pendingBill" @saved="replace" />
    <ImportStatementDialog v-model:visible="importDialog" :month="month" :pending="period.pendingExpenses" @imported="replace" />
    <WhatsAppDialog v-model:visible="whatsAppDialog" :month="month" />
    <ExportSpreadsheetDialog v-model:visible="exportDialog" :month="month" />
  </template>

  <OpenMonthDialog v-model:visible="openDialog" :suggested-month="nextToOpen" @opened="onOpened" />
</template>

<style scoped>
.page-header p {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
}

.pending {
  margin-bottom: 1.25rem;
}

.pending-list {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  width: 100%;
}

.pending-row {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: center;
  gap: 0.5rem;
}

.add-row {
  display: grid;
  grid-template-columns: 2fr 1fr 1fr 1fr auto;
  gap: 0.5rem;
  margin-top: 1rem;
}

.add-row.compact {
  grid-template-columns: repeat(auto-fit, minmax(9rem, 1fr));
  align-items: end;
}

.removal-reason {
  display: block;
}

.add-row.compact.rules {
  /* Labels and inputs line up across the row; the hints under the two selects hang below without pushing anything */
  grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr));
  align-items: start;
  gap: 0.75rem 1rem;
  max-width: 64rem;
  margin-top: 0;
}

.rules .field small {
  line-height: 1.35;
}

.rules > .p-button {
  grid-column: 1 / -1;
  justify-self: start;
}

:deep(.missing) {
  border-color: var(--owing);
}

@media (max-width: 900px) {
  .add-row {
    grid-template-columns: 1fr;
  }
}
</style>
