<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import SelectButton from 'primevue/selectbutton'
import ToggleSwitch from 'primevue/toggleswitch'
import type { ResidentStay, ResidentStayMonth } from '../types/api'
import { formatCurrency, formatMonth, nextMonth } from '../utils/format'

/**
 * Who lived in the house and when, one line per resident (like the old tab 4, which grows sideways month by month).
 * Each cell is a month: the colour says whether that month was paid; with "Mostrar valores" it shows the amount.
 */
const props = defineProps<{ stays: ResidentStay[] }>()

const who = ref<'all' | 'active'>('all')
const showValues = ref(false)
const scroller = ref<HTMLElement | null>(null)

/** Every month from the first move-in to the latest month. */
const months = computed(() => {
  if (!props.stays.length) return []
  const first = props.stays.reduce((min, s) => (s.firstMonth < min ? s.firstMonth : min), props.stays[0]!.firstMonth)
  const last = props.stays.reduce((max, s) => (s.lastMonth > max ? s.lastMonth : max), props.stays[0]!.lastMonth)
  const list: string[] = []
  for (let month = first; month <= last && list.length < 600; month = nextMonth(month)) list.push(month)
  return list
})

/** Year labels over the months: [{ year, span }] */
const years = computed(() => {
  const groups: { year: string; span: number }[] = []
  for (const month of months.value) {
    const year = month.slice(0, 4)
    const last = groups[groups.length - 1]
    if (last && last.year === year) last.span++
    else groups.push({ year, span: 1 })
  }
  return groups
})

const monthLetters = ['J', 'F', 'M', 'A', 'M', 'J', 'J', 'A', 'S', 'O', 'N', 'D']
const monthShort = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez']
const monthIndex = (month: string) => Number(month.slice(5, 7)) - 1

const rows = computed(() =>
  props.stays
    .filter((s) => who.value === 'all' || s.isActive)
    .slice()
    .sort((a, b) => a.firstMonth.localeCompare(b.firstMonth) || a.name.localeCompare(b.name))
    .map((stay) => {
      const byMonth = new Map(stay.months.map((m) => [m.referenceMonth, m]))
      return {
        stay,
        cells: months.value.map((month, index) => {
          const data = byMonth.get(month) ?? null
          return {
            month,
            data,
            starts: !!data && !byMonth.has(months.value[index - 1] ?? ''),
            ends: !!data && !byMonth.has(months.value[index + 1] ?? ''),
          }
        }),
      }
    }),
)

/** Paid in full / paid less / waiting / refund (the house paid them back). */
function state(month: ResidentStayMonth) {
  if (month.amountDue < 0) return 'refund'
  if (month.paid === null) return 'waiting'
  return month.paid < month.amountDue ? 'short' : 'paid'
}

const stateText: Record<string, string> = {
  paid: 'pago',
  short: 'pago a menos',
  waiting: 'aguardando',
  refund: 'recebeu reembolso',
}

function describe(name: string, month: string, data: ResidentStayMonth) {
  const paid = data.paid !== null && data.paid !== data.amountDue ? `, pagou ${formatCurrency(data.paid)}` : ''
  return `${name}, ${formatMonth(month)}: ${formatCurrency(data.amountDue)} (${stateText[state(data)]}${paid})`
}

function stayLength(stay: ResidentStay) {
  const y = Math.floor(stay.monthCount / 12)
  const m = stay.monthCount % 12
  return [y ? `${y}a` : '', m ? `${m}m` : ''].filter(Boolean).join(' ') || '0m'
}

const shortValue = (value: number) =>
  new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 0 }).format(Math.round(value))

/** The latest months are the interesting ones: start scrolled to the end. */
async function scrollToEnd() {
  await nextTick()
  if (scroller.value) scroller.value.scrollLeft = scroller.value.scrollWidth
}

// The tab may be hidden when this mounts (no width yet): scroll when it first becomes visible
let wasHidden = true
const observer = new ResizeObserver(([entry]) => {
  const visible = (entry?.contentRect.width ?? 0) > 0
  if (visible && wasHidden) scrollToEnd()
  wasHidden = !visible
})
watch(scroller, (element, previous) => {
  if (previous) observer.unobserve(previous)
  if (element) observer.observe(element)
})
onBeforeUnmount(() => observer.disconnect())
watch([() => props.stays.length, showValues], scrollToEnd)
</script>

<template>
  <div class="timeline-tools">
    <SelectButton
      v-model="who"
      :options="[
        { label: 'Todos', value: 'all' },
        { label: 'Moram agora', value: 'active' },
      ]"
      option-label="label"
      option-value="value"
      :allow-empty="false"
      aria-label="Quem mostrar"
    />
    <label class="values-toggle">
      <ToggleSwitch v-model="showValues" />
      Mostrar valores
    </label>
    <ul class="legend" aria-label="Legenda">
      <li><span class="dot paid" />pago</li>
      <li><span class="dot short" />pago a menos</li>
      <li><span class="dot waiting" />aguardando</li>
      <li><span class="dot refund" />reembolso</li>
    </ul>
  </div>

  <p v-if="!rows.length" class="muted">Ninguém para mostrar.</p>

  <div v-else ref="scroller" class="timeline" :class="{ 'with-values': showValues }" :style="{ '--months': months.length }">
    <div class="timeline-grid" role="table" aria-label="Tempo de cada morador na rep">
      <!-- Header: years, then months -->
      <div class="corner corner-years" role="presentation" />
      <div
        v-for="group in years"
        :key="group.year"
        class="year"
        :style="{ gridColumn: `span ${group.span}` }"
        role="presentation"
      >
        {{ group.year }}
      </div>
      <div class="corner corner-months" role="presentation" />
      <div
        v-for="month in months"
        :key="month"
        class="month-label"
        :class="{ 'year-start': monthIndex(month) === 0 }"
        role="presentation"
      >
        {{ showValues ? monthShort[monthIndex(month)] : monthLetters[monthIndex(month)] }}
      </div>

      <!-- One line per resident -->
      <template v-for="row in rows" :key="row.stay.residentId">
        <div class="name" role="rowheader">
          <span class="name-text" :class="{ active: row.stay.isActive }">{{ row.stay.name }}</span>
          <span class="muted length">{{ stayLength(row.stay) }}</span>
        </div>
        <div
          v-for="cell in row.cells"
          :key="cell.month"
          class="cell"
          :class="{ 'year-start': monthIndex(cell.month) === 0 }"
          role="cell"
        >
          <span
            v-if="cell.data"
            class="bar"
            :class="[state(cell.data), { starts: cell.starts, ends: cell.ends }]"
            :title="describe(row.stay.name, cell.month, cell.data)"
          >
            <template v-if="showValues">{{ shortValue(cell.data.amountDue) }}</template>
          </span>
        </div>
      </template>
    </div>
  </div>
</template>

<style scoped>
.timeline-tools {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem 1.5rem;
  margin-bottom: 1rem;
}

.values-toggle {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 0.93rem;
  cursor: pointer;
}

.legend {
  display: flex;
  flex-wrap: wrap;
  gap: 0.35rem 1rem;
  list-style: none;
  margin: 0 0 0 auto;
  padding: 0;
  font-size: 0.85rem;
  color: var(--ink-soft);
}

.legend li {
  display: flex;
  align-items: center;
  gap: 0.35rem;
}

.dot {
  width: 0.8rem;
  height: 0.8rem;
  border-radius: 3px;
}

/* ---------- the grid ---------- */

.timeline {
  --cell: 0.95rem;
  --name: 10.5rem;
  overflow-x: auto;
  border: 1px solid var(--line);
  border-radius: var(--radius-control);
}

.timeline.with-values {
  --cell: 3.1rem;
}

.timeline-grid {
  display: grid;
  grid-template-columns: var(--name) repeat(var(--months), var(--cell));
  width: max-content;
  min-width: 100%;
}

.corner,
.name {
  position: sticky;
  left: 0;
  z-index: 2;
  background: var(--surface);
  border-right: 1px solid var(--line);
}

.year {
  padding: 0.35rem 0.4rem 0.1rem;
  font-family: var(--font-display);
  font-weight: 650;
  font-size: 0.85rem;
  border-left: 1px solid var(--line);
  white-space: nowrap;
  overflow: hidden;
}

.month-label {
  padding-bottom: 0.3rem;
  text-align: center;
  font-size: 0.68rem;
  color: var(--ink-soft);
  border-bottom: 1px solid var(--line);
}

.corner-months {
  border-bottom: 1px solid var(--line);
}

.year-start {
  border-left: 1px solid var(--line);
}

.name {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 0.5rem;
  padding: 0 0.6rem;
  height: 1.9rem;
  line-height: 1.9rem;
  font-size: 0.9rem;
  overflow: hidden;
}

.name-text {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.name-text.active {
  font-weight: 650;
}

.length {
  flex: none;
  font-size: 0.75rem;
}

.cell {
  display: flex;
  align-items: center;
  height: 1.9rem;
}

/* A month lived. Neighbouring months join into one bar; rounded where the stay starts and ends. */
.bar {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  height: 1.05rem;
  font-size: 0.68rem;
  font-variant-numeric: tabular-nums;
  color: #fff;
  cursor: default;
}

.bar.starts {
  border-top-left-radius: 999px;
  border-bottom-left-radius: 999px;
  margin-left: 2px;
}

.bar.ends {
  border-top-right-radius: 999px;
  border-bottom-right-radius: 999px;
  margin-right: 2px;
}

.with-values .bar {
  height: 1.35rem;
}

.paid {
  background: var(--brand-strong);
}

.short {
  background: var(--owing);
}

.waiting {
  background: repeating-linear-gradient(135deg, var(--nav-accent, #b897e2) 0 4px, var(--brand-soft, #f3edfc) 4px 8px);
  color: var(--ink);
}

.refund {
  background: var(--refund);
}

@media (max-width: 640px) {
  .timeline {
    --name: 7.5rem;
  }

  .legend {
    margin-left: 0;
  }
}
</style>
