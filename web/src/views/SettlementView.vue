<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import DatePicker from 'primevue/datepicker'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import StatusTag from '../components/StatusTag.vue'
import MonthSwitcher from '../components/MonthSwitcher.vue'
import StatementFilePicker from '../components/StatementFilePicker.vue'
import { settlementApi, type PaidBillInput, type PaymentInput } from '../api/settlement'
import { billingPeriodsApi } from '../api/billingPeriods'
import { importRulesApi } from '../api/settings'
import ColumnFilter from '../components/ColumnFilter.vue'
import { useTableFilters } from '../composables/useTableFilters'
import { useAction } from '../composables/useAction'
import { useMonths } from '../composables/useMonths'
import type { BankStatementLine, BillSettlement, ResidentSettlement, Settlement } from '../types/api'
import { categoryLabels, formatCurrency, formatDate, formatMonth, monthName, todayIso } from '../utils/format'

const props = defineProps<{ month?: string }>()
const router = useRouter()
const confirm = useConfirm()
const { busy, run } = useAction()
const { months, loaded, load: loadMonths, latest } = useMonths()

const settlement = ref<Settlement | null>(null)
const statementRead = ref(false)
/** Suggestions the person kept ticked, by resident id / expense id */
const acceptedResidents = ref<Record<string, boolean>>({})
const acceptedBills = ref<Record<string, boolean>>({})

const settleable = computed(() => months.value.filter((m) => m.status !== 'Open'))
const month = computed(() => settlement.value?.referenceMonth ?? '')
const openMonth = computed(() => latest('Open')?.referenceMonth)

onMounted(async () => {
  await run(loadMonths)
  await showMonth(props.month)
})

watch(() => props.month, (value) => showMonth(value))

async function showMonth(requested?: string) {
  // "||": the router gives an empty string (not undefined) for the optional :month when it is missing
  const target = requested || latest('Published')?.referenceMonth || settleable.value[0]?.referenceMonth
  statementRead.value = false
  if (!target) {
    settlement.value = null
    return
  }
  settlement.value = (await run(() => settlementApi.get(target))) ?? null
}

function switchMonth(value: string) {
  router.push({ name: 'settlement', params: { month: value } })
}

function show(updated: Settlement | undefined, keepUnmatched = true) {
  if (!updated) return
  const unmatched = keepUnmatched && settlement.value ? settlement.value.unmatchedLines : updated.unmatchedLines
  const ignored = keepUnmatched && settlement.value ? settlement.value.ignoredLineCount : updated.ignoredLineCount
  settlement.value = { ...updated, unmatchedLines: unmatched, ignoredLineCount: ignored }
}

// ---------- reading the statement ----------

async function read(file: File) {
  const result = await run(() => settlementApi.reconcile(month.value, file))
  if (!result) return
  settlement.value = result
  statementRead.value = true
  acceptedResidents.value = Object.fromEntries(result.residents.filter((r) => r.suggestion).map((r) => [r.residentId, true]))
  acceptedBills.value = Object.fromEntries(result.bills.filter((b) => b.suggestion).map((b) => [b.expenseId, true]))
}

const acceptedCount = computed(
  () => Object.values(acceptedResidents.value).filter(Boolean).length + Object.values(acceptedBills.value).filter(Boolean).length,
)

async function applySuggestions() {
  const s = settlement.value
  if (!s) return

  const payments: PaymentInput[] = s.residents
    .filter((r) => r.suggestion && acceptedResidents.value[r.residentId])
    .map((r) => ({
      residentId: r.residentId,
      amount: r.balance > 0 ? r.suggestion!.amount : -r.suggestion!.amount,
      paidOn: r.suggestion!.date,
      externalReference: r.suggestion!.reference,
    }))

  const paidBills: PaidBillInput[] = s.bills
    .filter((b) => b.suggestion && acceptedBills.value[b.expenseId])
    .map((b) => ({ expenseId: b.expenseId, paidOn: b.suggestion!.date, paymentReference: b.suggestion!.reference }))

  const updated = await run(() => settlementApi.apply(month.value, payments, paidBills), 'Sugestões confirmadas')
  if (updated) {
    acceptedResidents.value = {}
    acceptedBills.value = {}
    show(updated)
  }
}

// ---------- manual payments ----------

const paymentDialog = ref(false)
const paymentForId = ref<string | null>(null)
/** Always the latest data of the resident in the dialog (it changes when a payment is added or removed). */
const paymentFor = computed(() => settlement.value?.residents.find((r) => r.residentId === paymentForId.value) ?? null)
const paymentForm = ref<{ amount: number | null; paidOn: Date; note: string }>({ amount: null, paidOn: new Date(), note: '' })

function openPayment(resident: ResidentSettlement) {
  paymentForId.value = resident.residentId
  paymentForm.value = { amount: resident.balance || null, paidOn: new Date(), note: '' }
  paymentDialog.value = true
}

// ---------- approve everything ----------

/**
 * "Marcar tudo como pago": every resident with something left is settled and every bill gets paid.
 * Uses the statement line when there is a ticked suggestion; otherwise today's date, without a statement line.
 * Exceptions are fixed afterwards in each resident's detail.
 */
function approveAll() {
  const s = settlement.value
  if (!s) return

  const payments: PaymentInput[] = s.residents
    .filter((r) => r.balance !== 0)
    .map((r) =>
      r.suggestion && acceptedResidents.value[r.residentId]
        ? { residentId: r.residentId, amount: r.balance > 0 ? r.suggestion.amount : -r.suggestion.amount, paidOn: r.suggestion.date, externalReference: r.suggestion.reference }
        : { residentId: r.residentId, amount: r.balance, paidOn: todayIso(), note: 'Confirmado em lote' },
    )

  const paidBills: PaidBillInput[] = s.bills
    .filter((b) => !b.paidOn)
    .map((b) =>
      b.suggestion && acceptedBills.value[b.expenseId]
        ? { expenseId: b.expenseId, paidOn: b.suggestion.date, paymentReference: b.suggestion.reference }
        : { expenseId: b.expenseId, paidOn: todayIso() },
    )

  if (payments.length + paidBills.length === 0) return

  confirm.require({
    header: 'Marcar tudo como pago',
    message: `${payments.length} morador(es) ficam quitados e ${paidBills.length} conta(s) ficam pagas, com a data de hoje (ou a do extrato, nas sugestões marcadas). Depois dá para ajustar qualquer um clicando na linha.`,
    acceptProps: { label: 'Marcar tudo' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => {
      const updated = await run(() => settlementApi.apply(month.value, payments, paidBills), 'Tudo marcado como pago')
      if (updated) {
        acceptedResidents.value = {}
        acceptedBills.value = {}
        show(updated)
      }
    },
  })
}

const pendingCount = computed(
  () => (settlement.value?.residents.filter((r) => r.balance !== 0).length ?? 0) + (settlement.value?.bills.filter((b) => !b.paidOn).length ?? 0),
)

async function savePayment() {
  const resident = paymentFor.value
  const { amount, paidOn, note } = paymentForm.value
  if (!resident || !amount) return
  const updated = await run(
    () => settlementApi.recordPayment(month.value, { residentId: resident.residentId, amount, paidOn: todayIso(paidOn), note: note || null }),
    'Pagamento registrado',
  )
  if (updated) {
    paymentDialog.value = false
    show(updated)
  }
}

function removePayment(resident: ResidentSettlement, paymentId: string) {
  confirm.require({
    header: 'Remover pagamento',
    message: `Remover este pagamento de ${resident.residentName}?`,
    acceptProps: { label: 'Remover', severity: 'danger' },
    rejectProps: { label: 'Cancelar', text: true },
    accept: async () => show(await run(() => settlementApi.removePayment(month.value, paymentId), 'Pagamento removido')),
  })
}

// ---------- bills ----------

async function markPaid(bill: BillSettlement, fromPersonalAccount: boolean) {
  show(await run(() => settlementApi.markBillPaid(month.value, { expenseId: bill.expenseId, paidOn: todayIso(), paidFromPersonalAccount: fromPersonalAccount })))
}

async function markUnpaid(bill: BillSettlement) {
  show(await run(() => settlementApi.markBillUnpaid(month.value, bill.expenseId)))
}

// ---------- leftover lines ----------

function removeLine(reference: string) {
  if (settlement.value) {
    settlement.value = { ...settlement.value, unmatchedLines: settlement.value.unmatchedLines.filter((l) => l.reference !== reference) }
  }
}

async function addToOpenMonth(line: BankStatementLine) {
  const target = openMonth.value
  if (!target) return
  const added = await run(
    () => billingPeriodsApi.addExpense(target, {
      category: line.suggestedCategory ?? 'Groceries',
      description: line.suggestedDescription,
      amount: line.amount,
      paidByResidentId: null,
      externalReference: line.reference,
    }),
    `Lançado em ${formatMonth(target)}`,
  )
  if (added) removeLine(line.reference)
}

const ruleDialog = ref(false)
const rulePattern = ref('')

function ignoreLikeThis(line: BankStatementLine) {
  rulePattern.value = line.description
  ruleDialog.value = true
}

async function saveIgnoreRule() {
  const created = await run(
    () => importRulesApi.create({ pattern: rulePattern.value, category: 'Other', description: null, ignore: true }),
    'Regra criada: linhas assim serão ignoradas',
  )
  if (created) {
    ruleDialog.value = false
    if (settlement.value) {
      const pattern = created.pattern
      const normalize = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').toUpperCase().replace(/\s+/g, ' ')
      const ignored = settlement.value.unmatchedLines.filter((l) => normalize(`${l.type} ${l.description}`).includes(pattern))
      settlement.value = {
        ...settlement.value,
        unmatchedLines: settlement.value.unmatchedLines.filter((l) => !ignored.includes(l)),
        ignoredLineCount: settlement.value.ignoredLineCount + ignored.length,
      }
    }
  }
}

// ---------- close ----------

const settledResidents = computed(() => settlement.value?.residents.filter((r) => r.balance === 0).length ?? 0)
const paidBills = computed(() => settlement.value?.bills.filter((b) => b.paidOn).length ?? 0)

async function close() {
  const updated = await run(() => settlementApi.close(month.value), `${formatMonth(month.value)} fechado`)
  if (updated) {
    show(updated)
    await loadMonths()
  }
}

async function reopen() {
  const updated = await run(() => billingPeriodsApi.reopen(month.value), `${formatMonth(month.value)} reaberto`)
  if (updated) {
    await loadMonths()
    await showMonth(month.value)
  }
}

function balanceClass(balance: number) {
  return balance === 0 ? 'is-paid' : balance > 0 ? 'is-owing' : 'is-refund'
}

// ---------- column filters ----------

const residentFilters = useTableFilters('residentName', '_due', '_payments', '_balance', '_suggestion')
const residentRows = computed(() =>
  (settlement.value?.residents ?? []).map((r) => ({
    ...r,
    _due: r.amountDue >= 0 ? formatCurrency(r.amountDue) : `recebe ${formatCurrency(-r.amountDue)}`,
    _payments: r.payments.map((p) => `${formatCurrency(p.amount)} ${formatDate(p.paidOn)}`).join(' '),
    _balance: r.balance === 0 ? 'quitado' : r.balance > 0 ? formatCurrency(r.balance) : `devolver ${formatCurrency(-r.balance)}`,
    _suggestion: r.suggestion ? `${formatDate(r.suggestion.date)} ${r.suggestion.description}` : '',
  })),
)

const billFilters = useTableFilters('_bill', '_amount', '_situation', '_suggestion')
const billRows = computed(() =>
  (settlement.value?.bills ?? []).map((b) => ({
    ...b,
    _bill: `${b.description} ${categoryLabels[b.category]}`,
    _amount: formatCurrency(b.amount),
    _situation: b.paidOn ? `Paga em ${formatDate(b.paidOn)}${b.paidFromPersonalAccount ? ' pela conta pessoal' : ''}` : 'Em aberto',
    _suggestion: b.suggestion ? `${formatDate(b.suggestion.date)} ${b.suggestion.description}` : '',
  })),
)

const lineFilters = useTableFilters('_date', '_text', '_amount')
const lineRows = computed(() =>
  (settlement.value?.unmatchedLines ?? []).map((l) => ({
    ...l,
    _date: formatDate(l.date),
    _text: `${l.type} ${l.description}`,
    _amount: `${l.direction === 'Credit' ? '+' : '−'} ${formatCurrency(l.amount)}`,
  })),
)

</script>

<template>
  <section v-if="loaded && !settlement" class="panel empty">
    <h2>Nada para conferir</h2>
    <p>A conferência começa depois que um mês é publicado e a mensagem vai para o grupo.</p>
    <Button label="Ir para o fechamento" @click="router.push({ name: 'closing' })" />
  </section>

  <template v-else-if="settlement">
    <header class="page-header">
      <div>
        <h1>Conferência de {{ monthName(settlement.referenceMonth) }}</h1>
        <p>
          <StatusTag :status="settlement.status" hint />
          Envie o extrato do mês seguinte: o sistema sugere quem pagou e quais contas saíram. Nada é salvo antes de você
          confirmar.
        </p>
      </div>
      <div class="actions">
        <MonthSwitcher :months="settleable" :model-value="settlement.referenceMonth" @update:model-value="switchMonth" />
        <StatementFilePicker v-if="settlement.status === 'Published'" label="Enviar extrato" :loading="busy" @selected="read" />
      </div>
    </header>

    <section class="panel progress">
      <div>
        <span class="big money">{{ settledResidents }}/{{ settlement.residents.length }}</span>
        <span class="muted">moradores quitados</span>
      </div>
      <div>
        <span class="big money">{{ paidBills }}/{{ settlement.bills.length }}</span>
        <span class="muted">contas pagas</span>
      </div>
      <div v-if="statementRead">
        <span class="big money">{{ settlement.ignoredLineCount }}</span>
        <span class="muted">linhas ignoradas por regra</span>
      </div>
      <div class="actions push">
        <Button v-if="acceptedCount > 0" :label="`Confirmar ${acceptedCount} sugestão(ões)`" icon="pi pi-check" severity="secondary" @click="applySuggestions" />
        <Button
          v-if="settlement.status === 'Published' && pendingCount > 0"
          label="Marcar tudo como pago"
          icon="pi pi-check-circle"
          @click="approveAll"
        />
        <Button v-if="settlement.status === 'Published'" label="Fechar o mês" icon="pi pi-lock" :severity="settlement.isSettled ? undefined : 'secondary'" :disabled="!settlement.isSettled" @click="close" />
        <Button v-if="settlement.status === 'Closed'" label="Reabrir conferência" severity="secondary" text @click="reopen" />
      </div>
    </section>

    <section class="panel">
      <div class="panel-header"><h2>Moradores</h2></div>
      <DataTable
        :value="residentRows"
        data-key="residentId"
        size="small"
        row-hover
        class="clickable"
        v-model:filters="residentFilters"
        filter-display="row"
        @row-click="(e) => openPayment(e.data as ResidentSettlement)"
      >
        <Column field="residentName" header="Morador" filter-field="residentName" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
        </Column>
        <Column header="Valor do mês" class="col-money" filter-field="_due" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ data.amountDue >= 0 ? formatCurrency(data.amountDue) : `recebe ${formatCurrency(-data.amountDue)}` }}</template>
        </Column>
        <Column header="Pagamentos" filter-field="_payments" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <span v-if="data.payments.length === 0" class="muted">—</span>
            <span v-for="payment in data.payments" :key="payment.id" class="chip">
              <span class="money">{{ formatCurrency(payment.amount) }}</span>
              <span class="muted">{{ formatDate(payment.paidOn) }}</span>
              <button v-if="settlement.status === 'Published'" type="button" class="chip-remove" :aria-label="`Remover pagamento de ${data.residentName}`" @click.stop="removePayment(data, payment.id)">
                <i class="pi pi-times" aria-hidden="true" />
              </button>
            </span>
          </template>
        </Column>
        <Column header="Falta" class="col-money" filter-field="_balance" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <strong :class="balanceClass(data.balance)">
              {{ data.balance === 0 ? 'quitado' : data.balance > 0 ? formatCurrency(data.balance) : `devolver ${formatCurrency(-data.balance)}` }}
            </strong>
          </template>
        </Column>
        <Column header="No extrato" filter-field="_suggestion" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <label v-if="data.suggestion" class="suggestion" @click.stop>
              <Checkbox v-model="acceptedResidents[data.residentId]" binary />
              <span>
                {{ formatDate(data.suggestion.date) }} {{ data.suggestion.description }}
                <Tag :value="data.suggestion.matchedBy === 'Name' ? 'nome e valor' : 'só valor'" :severity="data.suggestion.matchedBy === 'Name' ? 'success' : 'warn'" />
              </span>
            </label>
          </template>
        </Column>
        <Column header-style="width: 9rem">
          <template #body="{ data }">
            <Button v-if="settlement.status === 'Published'" :label="data.balance !== 0 ? 'Registrar' : 'Detalhe'" size="small" text @click.stop="openPayment(data)" />
          </template>
        </Column>
      </DataTable>
    </section>

    <section class="panel">
      <div class="panel-header">
        <div>
          <h2>Contas do mês</h2>
          <p>Despesas pagas por moradores não aparecem aqui: elas já viraram reembolso no valor de cada um.</p>
        </div>
      </div>
      <DataTable :value="billRows" data-key="expenseId" size="small" v-model:filters="billFilters" filter-display="row">
        <Column field="description" header="Conta" filter-field="_bill" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            {{ data.description }} <span class="muted">({{ categoryLabels[data.category as BillSettlement['category']] }})</span>
          </template>
        </Column>
        <Column header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
        </Column>
        <Column header="Situação" filter-field="_situation" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <span v-if="data.paidOn" class="is-paid">
              Paga em {{ formatDate(data.paidOn) }}{{ data.paidFromPersonalAccount ? ' pela conta pessoal' : '' }}
            </span>
            <span v-else class="is-owing">Em aberto</span>
          </template>
        </Column>
        <Column header="No extrato" filter-field="_suggestion" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <label v-if="data.suggestion" class="suggestion">
              <Checkbox v-model="acceptedBills[data.expenseId]" binary />
              <span>{{ formatDate(data.suggestion.date) }} {{ data.suggestion.description }}</span>
            </label>
          </template>
        </Column>
        <Column header-style="width: 16rem">
          <template #body="{ data }">
            <template v-if="settlement.status === 'Published'">
              <span v-if="!data.paidOn" class="actions">
                <Button label="Paga" size="small" text @click="markPaid(data, false)" />
                <Button label="Pela conta pessoal" size="small" text @click="markPaid(data, true)" />
              </span>
              <Button v-else label="Desfazer" size="small" text severity="secondary" @click="markUnpaid(data)" />
            </template>
          </template>
        </Column>
      </DataTable>
    </section>

    <section v-if="statementRead" class="panel">
      <div class="panel-header">
        <div>
          <h2>Linhas que sobraram</h2>
          <p>Não são pagamento de morador nem conta deste mês. Pode ser algo que você pagou e esqueceu de lançar.</p>
        </div>
      </div>
      <Message v-if="settlement.unmatchedLines.length === 0" severity="success" :closable="false">Nenhuma linha solta no extrato.</Message>
      <DataTable v-else :value="lineRows" data-key="reference" size="small" v-model:filters="lineFilters" filter-display="row">
        <Column header="Data" filter-field="_date" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ formatDate(data.date) }}</template>
        </Column>
        <Column header="No extrato" filter-field="_text" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">{{ data.type }} {{ data.description }}</template>
        </Column>
        <Column header="Valor" class="col-money" filter-field="_amount" :show-filter-menu="false">
          <template #filter="{ filterModel, filterCallback }"><ColumnFilter :model="filterModel" :apply="filterCallback" /></template>
          <template #body="{ data }">
            <span :class="data.direction === 'Credit' ? 'is-paid' : ''">{{ data.direction === 'Credit' ? '+' : '−' }} {{ formatCurrency(data.amount) }}</span>
          </template>
        </Column>
        <Column header-style="width: 20rem">
          <template #body="{ data }">
            <span class="actions">
              <Button v-if="openMonth && data.direction === 'Debit'" :label="`Lançar em ${monthName(openMonth)}`" size="small" text @click="addToOpenMonth(data)" />
              <Button label="Ignorar linhas assim" size="small" text severity="secondary" @click="ignoreLikeThis(data)" />
            </span>
          </template>
        </Column>
      </DataTable>
    </section>

    <Dialog v-model:visible="paymentDialog" modal :header="paymentFor ? paymentFor.residentName : 'Pagamento'" :style="{ width: '30rem' }">
      <div v-if="paymentFor" class="detail">
        <dl class="totals first">
          <div><dt>Valor do mês</dt><dd>{{ formatCurrency(paymentFor.amountDue) }}</dd></div>
          <div><dt>Pago</dt><dd class="is-paid">{{ formatCurrency(paymentFor.paid) }}</dd></div>
          <div>
            <dt>Falta</dt>
            <dd :class="balanceClass(paymentFor.balance)">{{ paymentFor.balance === 0 ? 'quitado' : formatCurrency(paymentFor.balance) }}</dd>
          </div>
        </dl>
        <ul v-if="paymentFor.payments.length" class="payments">
          <li v-for="payment in paymentFor.payments" :key="payment.id">
            <span class="money">{{ formatCurrency(payment.amount) }}</span>
            <span class="muted">{{ formatDate(payment.paidOn) }}{{ payment.note ? `, ${payment.note}` : '' }}{{ payment.externalReference ? ', pelo extrato' : '' }}</span>
            <Button
              v-if="settlement.status === 'Published'"
              icon="pi pi-trash"
              text
              rounded
              severity="secondary"
              size="small"
              aria-label="Remover pagamento"
              @click="removePayment(paymentFor, payment.id)"
            />
          </li>
        </ul>
        <p v-else class="muted">Nenhum pagamento registrado.</p>
      </div>
      <form v-if="settlement.status === 'Published'" class="form-grid" @submit.prevent="savePayment">
        <h3>Registrar pagamento</h3>
        <p class="muted">Para pagamentos fora do extrato (dinheiro, outra conta) ou para corrigir um valor. Valor negativo é um reembolso da rep.</p>
        <div class="field">
          <label for="payment-amount">Valor</label>
          <InputNumber v-model="paymentForm.amount" input-id="payment-amount" mode="currency" currency="BRL" locale="pt-BR" />
        </div>
        <div class="field">
          <label for="payment-date">Data</label>
          <DatePicker v-model="paymentForm.paidOn" input-id="payment-date" date-format="dd/mm/yy" />
        </div>
        <div class="field">
          <label for="payment-note">Observação</label>
          <InputText id="payment-note" v-model="paymentForm.note" placeholder="Opcional" />
        </div>
      </form>
      <template #footer>
        <Button label="Fechar" text @click="paymentDialog = false" />
        <Button v-if="settlement.status === 'Published'" label="Registrar pagamento" :disabled="!paymentForm.amount" :loading="busy" @click="savePayment" />
      </template>
    </Dialog>

    <Dialog v-model:visible="ruleDialog" modal header="Ignorar linhas assim" :style="{ width: '28rem' }">
      <form class="form-grid" @submit.prevent="saveIgnoreRule">
        <p class="muted">
          Toda linha do extrato que contiver este texto será ignorada, como as transferências para a sua conta pessoal.
          Deixe só a parte que se repete.
        </p>
        <div class="field">
          <label for="rule-pattern">Texto</label>
          <InputText id="rule-pattern" v-model="rulePattern" />
        </div>
      </form>
      <template #footer>
        <Button label="Cancelar" text @click="ruleDialog = false" />
        <Button label="Criar regra" :disabled="rulePattern.trim().length < 3" @click="saveIgnoreRule" />
      </template>
    </Dialog>
  </template>
</template>

<style scoped>
.page-header p {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
}

.progress {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 2.5rem;
  margin-bottom: 1.25rem;
}

.progress > div:not(.actions) {
  display: flex;
  flex-direction: column;
}

.big {
  font-family: var(--font-display);
  font-size: 1.75rem;
  font-weight: 650;
}

.push {
  margin-left: auto;
}

.chip {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  padding: 0.1rem 0.25rem 0.1rem 0.6rem;
  margin: 0.1rem 0.25rem 0.1rem 0;
  border-radius: 999px;
  background: var(--paper);
  font-size: 0.88rem;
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

.clickable :deep(tbody tr) {
  cursor: pointer;
}

.payments {
  list-style: none;
  padding: 0;
  margin: 0 0 1.25rem;
}

.payments li {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.35rem 0;
  border-bottom: 1px solid var(--line);
}

.payments li .muted {
  flex: 1;
  font-size: 0.9rem;
}

.totals.first {
  margin: 0 0 1rem;
  padding-top: 0;
  border-top: 0;
}

.suggestion {
  display: flex;
  gap: 0.5rem;
  align-items: flex-start;
  cursor: pointer;
}

@media (max-width: 640px) {
  .progress {
    gap: 0.75rem 1.5rem;
  }

  .progress .actions {
    width: 100%;
    margin-left: 0;
  }

  .progress .actions > * {
    flex: 1 1 auto;
  }

  .big {
    font-size: 1.4rem;
  }

  .suggestion {
    text-align: left;
  }
}
</style>
