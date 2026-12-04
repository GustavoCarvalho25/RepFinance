import { computed, ref } from 'vue'
import { billingPeriodsApi } from '../api/billingPeriods'
import type { BillingPeriodStatus, BillingPeriodSummary } from '../types/api'
import { currentMonth, nextMonth, previousMonth } from '../utils/format'

/** The list of months (most recent first) and the questions every screen asks about it. */
export function useMonths() {
  const months = ref<BillingPeriodSummary[]>([])
  const loaded = ref(false)

  async function load() {
    months.value = await billingPeriodsApi.list()
    loaded.value = true
  }

  const latest = (status: BillingPeriodStatus) => months.value.find((m) => m.status === status)

  /**
   * The month to open next. Expenses are closed the month after they happen,
   * so with nothing registered yet the suggestion is last month (in December, "Novembro").
   */
  const nextToOpen = computed(() => {
    const newest = months.value[0]
    return newest ? nextMonth(newest.referenceMonth) : previousMonth(currentMonth())
  })

  return { months, loaded, load, latest, nextToOpen }
}
