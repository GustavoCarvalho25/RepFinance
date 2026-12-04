<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import QRCode from 'qrcode'
import Button from 'primevue/button'
import DataTable from 'primevue/datatable'
import Column from 'primevue/column'
import DatePicker from 'primevue/datepicker'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import Tag from 'primevue/tag'
import { useConfirm } from 'primevue/useconfirm'
import { errorMessage } from '../api/http'
import { portalApi } from '../api/portal'
import StatusTag from '../components/StatusTag.vue'
import { useAction } from '../composables/useAction'
import { RouterLink } from 'vue-router'
import { useSession } from '../stores/session'
import type { ExpenseCategory, Portal, Purchase, PurchaseStatus } from '../types/api'
import { categoryLabels, categoryOptions, formatCurrency, formatDate, formatMonth, todayIso } from '../utils/format'

/** The resident's own page: what they owe, what they paid, and the purchases they sent for the house. */
const { busy, run } = useAction()
const session = useSession()
const confirm = useConfirm()
const portal = ref<Portal | null>(null)
const loadError = ref<string | null>(null)

onMounted(load)

async function load() {
  try {
    portal.value = await portalApi.get()
  } catch (e) {
    loadError.value = errorMessage(e)
  }
}

const current = computed(() => portal.value?.current ?? null)

// ---------- paying with Pix ----------

const qr = ref<string | null>(null)
watch(
  () => current.value?.pixCode,
  async (code) => {
    qr.value = code ? await QRCode.toDataURL(code, { margin: 1, width: 220 }) : null
  },
  { immediate: true },
)

const pixCopied = ref(false)
async function copyPix() {
  if (!current.value?.pixCode) return
  await navigator.clipboard.writeText(current.value.pixCode)
  pixCopied.value = true
  setTimeout(() => (pixCopied.value = false), 2500)
}

// ---------- sending a purchase ----------

const purchaseCategories = categoryOptions.filter((o) => o.value !== 'Rent')
const form = ref<{ description: string; amount: number | null; purchasedOn: Date; category: ExpenseCategory }>({
  description: '',
  amount: null,
  purchasedOn: new Date(),
  category: 'Groceries',
})

async function send() {
  const { description, amount, purchasedOn, category } = form.value
  if (!description.trim() || !amount) return
  const sent = await run(
    () => portalApi.sendPurchase({ description: description.trim(), amount, purchasedOn: todayIso(purchasedOn), category }),
    'Compra enviada',
  )
  if (sent) {
    form.value = { description: '', amount: null, purchasedOn: new Date(), category }
    await load()
  }
}

function cancel(purchase: Purchase) {
  confirm.require({
    header: 'Cancelar compra',
    message: `"${purchase.description}" sai da sua conta do mês.`,
    acceptProps: { label: 'Cancelar compra', severity: 'danger' },
    rejectProps: { label: 'Voltar', text: true },
    accept: async () => {
      if (await run(() => portalApi.cancelPurchase(purchase.id), 'Compra cancelada')) await load()
    },
  })
}

const statusLabels: Record<PurchaseStatus, { label: string; severity: 'success' | 'warn' | 'secondary' }> = {
  Included: { label: 'No mês', severity: 'success' },
  Pending: { label: 'Vai para o próximo mês', severity: 'warn' },
  Removed: { label: 'Removida', severity: 'secondary' },
}
</script>

<template>
  <header class="page-header">
    <div>
      <h1>{{ portal ? `Olá, ${portal.name}` : 'Minha conta' }}</h1>
      <p>Quanto você deve, o que já pagou e o que comprou para a casa.</p>
    </div>
  </header>

  <Message v-if="loadError" severity="warn" :closable="false">
    {{ loadError }}
    <template v-if="session.house?.role !== 'Resident'">
      Em <RouterLink :to="{ name: 'settings' }">Configurações → Moradores</RouterLink>, use "Vincular conta" no seu morador.
    </template>
    <template v-else>Quem cuida das contas precisa ligar a sua conta ao seu cadastro de morador. Assim que fizer, esta página mostra o seu mês.</template>
  </Message>

  <template v-else-if="portal">
    <section class="panel bill">
      <template v-if="current">
        <div class="bill-top">
          <div>
            <span class="muted">{{ formatMonth(current.month) }}</span>
            <strong class="bill-amount money" :class="{ 'is-refund': current.amountDue < 0 }">
              {{ current.amountDue < 0 ? `recebe ${formatCurrency(-current.amountDue)}` : formatCurrency(current.amountDue) }}
            </strong>
          </div>
          <StatusTag :status="current.status" />
        </div>
        <p v-if="current.isPreview" class="muted">Prévia: o valor ainda pode mudar até o financeiro enviar o mês.</p>
        <p v-else-if="current.balance === 0" class="is-paid">Pago. Obrigado!</p>
        <p v-else-if="current.balance > 0" class="is-owing">Falta pagar {{ formatCurrency(current.balance) }}.</p>

        <dl class="breakdown">
          <div><dt>Aluguel e contas</dt><dd>{{ formatCurrency(current.rentSubtotal) }}</dd></div>
          <div v-if="current.kitty"><dt>Caixinha</dt><dd>{{ formatCurrency(current.kitty) }}</dd></div>
          <div v-if="current.fines"><dt>Multas</dt><dd>{{ formatCurrency(current.fines) }}</dd></div>
          <div v-if="current.reimbursements"><dt>Suas compras (adiantamento)</dt><dd class="is-paid">− {{ formatCurrency(current.reimbursements) }}</dd></div>
          <div v-if="current.discounts"><dt>Descontos</dt><dd class="is-paid">− {{ formatCurrency(current.discounts) }}</dd></div>
          <div v-if="!current.isPreview"><dt>Pago</dt><dd>{{ formatCurrency(current.paid) }}</dd></div>
        </dl>
      </template>
      <p v-else class="muted">Você ainda não está em nenhum mês da casa.</p>
    </section>

    <section v-if="current?.pixCode" class="panel pay">
      <img v-if="qr" :src="qr" :alt="`QR code do Pix de ${formatCurrency(current.balance)}`" class="pay-qr" width="180" height="180" />
      <div class="pay-text">
        <h2>Pagar {{ formatCurrency(current.balance) }} com Pix</h2>
        <p class="muted">
          Copie o código e cole no app do banco, em "Pix copia e cola", ou leia o QR code. O valor já vai certinho.
          <template v-if="current.pixKey"> Chave: {{ current.pixKey }}.</template>
        </p>
        <Button :label="pixCopied ? 'Copiado' : 'Copiar Pix'" :icon="pixCopied ? 'pi pi-check' : 'pi pi-copy'" @click="copyPix" />
      </div>
    </section>

    <section class="panel">
      <div class="panel-header">
        <div>
          <h2>Lançar uma compra para a casa</h2>
          <p v-if="portal.purchasesGoTo">Entra em {{ formatMonth(portal.purchasesGoTo) }} e é descontada do seu aluguel.</p>
          <p v-else>O mês atual já foi enviado: a compra entra no próximo mês, quando ele for aberto.</p>
        </div>
      </div>
      <form class="purchase-form" @submit.prevent="send">
        <div class="field grow">
          <label for="p-description">O que você comprou</label>
          <InputText id="p-description" v-model="form.description" placeholder="Ex.: cabo de rede" fluid />
        </div>
        <div class="field">
          <label for="p-amount">Valor</label>
          <InputNumber v-model="form.amount" input-id="p-amount" mode="currency" currency="BRL" locale="pt-BR" :min="0" fluid />
        </div>
        <div class="field">
          <label for="p-date">Data</label>
          <DatePicker v-model="form.purchasedOn" input-id="p-date" date-format="dd/mm/yy" :max-date="new Date()" fluid />
        </div>
        <div class="field">
          <label for="p-category">Categoria</label>
          <Select v-model="form.category" input-id="p-category" :options="purchaseCategories" option-label="label" option-value="value" fluid />
        </div>
        <Button type="submit" label="Enviar" icon="pi pi-send" :loading="busy" :disabled="!form.description.trim() || !form.amount" />
      </form>
    </section>

    <section class="panel">
      <div class="panel-header"><h2>Suas compras</h2></div>
      <DataTable :value="portal.purchases" data-key="id" size="small" paginator :rows="10">
        <template #empty>Nenhuma compra enviada ainda.</template>
        <Column field="description" header="Compra" />
        <Column header="Valor" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.amount) }}</template>
        </Column>
        <Column header="Data">
          <template #body="{ data }">{{ formatDate(data.purchasedOn) }}</template>
        </Column>
        <Column header="Categoria">
          <template #body="{ data }">{{ categoryLabels[data.category as ExpenseCategory] }}</template>
        </Column>
        <Column header="Situação">
          <template #body="{ data }">
            <Tag :value="statusLabels[data.status as PurchaseStatus].label" :severity="statusLabels[data.status as PurchaseStatus].severity" />
            <span v-if="data.status === 'Included'" class="muted"> {{ formatMonth(data.month) }}</span>
            <small v-if="data.status === 'Removed'" class="muted removal">
              {{ data.removedByResident ? 'cancelada por você' : `pelo financeiro${data.removalReason ? `: ${data.removalReason}` : ''}` }}
            </small>
          </template>
        </Column>
        <Column header-style="width: 7rem">
          <template #body="{ data }">
            <Button v-if="data.status !== 'Removed'" label="Cancelar" size="small" text severity="secondary" @click="cancel(data)" />
          </template>
        </Column>
      </DataTable>
    </section>

    <section v-if="portal.history.length" class="panel">
      <div class="panel-header"><h2>Meses anteriores</h2></div>
      <DataTable :value="portal.history" data-key="month" size="small" paginator :rows="12">
        <Column header="Mês">
          <template #body="{ data }">{{ formatMonth(data.month) }}</template>
        </Column>
        <Column header="Valor" class="col-money">
          <template #body="{ data }">{{ formatCurrency(data.amountDue) }}</template>
        </Column>
        <Column header="Pago" class="col-money">
          <template #body="{ data }">
            <span :class="data.balance > 0 ? 'is-owing' : 'is-paid'">{{ formatCurrency(data.paid) }}</span>
          </template>
        </Column>
        <Column header="Situação">
          <template #body="{ data }"><StatusTag :status="data.status" /></template>
        </Column>
      </DataTable>
    </section>
  </template>
</template>

<style scoped>
.bill {
  margin-bottom: 1.25rem;
}

.bill-top {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 1rem;
}

.bill-top > div {
  display: flex;
  flex-direction: column;
}

.bill-amount {
  font-family: var(--font-display);
  font-size: 2.4rem;
  font-weight: 700;
  letter-spacing: -0.02em;
}

.pay {
  display: flex;
  align-items: center;
  gap: 1.5rem;
  margin-bottom: 1.25rem;
  border-color: var(--jabuticaba);
}

.pay-qr {
  flex: none;
  border-radius: var(--radius-control);
  border: 1px solid var(--line);
}

.pay-text {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 0.6rem;
}

@media (max-width: 640px) {
  .pay {
    flex-direction: column-reverse;
    align-items: stretch;
  }

  .pay-qr {
    align-self: center;
  }
}

.breakdown {
  display: flex;
  flex-wrap: wrap;
  gap: 0.75rem 2rem;
  margin: 1rem 0 0;
  padding-top: 1rem;
  border-top: 1px solid var(--line);
}

.breakdown dt {
  font-size: 0.85rem;
  color: var(--ink-soft);
}

.breakdown dd {
  margin: 0;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}

.purchase-form {
  display: grid;
  grid-template-columns: 2fr 1fr 1fr 1fr auto;
  gap: 0.75rem;
  align-items: end;
}

.removal {
  display: block;
}

@media (max-width: 900px) {
  .purchase-form {
    grid-template-columns: 1fr 1fr;
  }

  .purchase-form .grow {
    grid-column: 1 / -1;
  }
}
</style>
