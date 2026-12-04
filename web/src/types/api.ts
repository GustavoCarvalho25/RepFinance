// Mirrors the DTOs of RepFinance.Application. Keep both sides in sync when the API changes.

export type BillingPeriodStatus = 'Open' | 'Published' | 'Closed'

export type ExpenseCategory =
  | 'Rent'
  | 'Internet'
  | 'Electricity'
  | 'Water'
  | 'Housekeeping'
  | 'Security'
  | 'Pet'
  | 'Groceries'
  | 'Subscription'
  | 'Gas'
  | 'Maintenance'
  | 'Other'

export type AdjustmentType = 'Fine' | 'Discount'

export interface Resident {
  id: string
  name: string
  isActive: boolean
}

export interface Room {
  id: string
  name: string
  score: number
  capacity: number
}

export interface BillingPeriodSummary {
  id: string
  referenceMonth: string
  status: BillingPeriodStatus
  residentCount: number
  totalExpenses: number
  publishedAt: string | null
}

export interface Occupancy {
  residentId: string
  residentName: string
  roomId: string
  roomName: string
  roomScore: number
}

export interface Expense {
  id: string
  category: ExpenseCategory
  description: string
  amount: number
  paidByResidentId: string | null
  paidByResidentName: string | null
}

export interface Adjustment {
  id: string
  residentId: string
  residentName: string
  type: AdjustmentType
  amount: number
  reason: string
}

export interface Statement {
  residentId: string
  residentName: string
  roomName: string
  sharedAreaShare: number
  roomShare: number
  expensesShare: number
  rentSubtotal: number
  kitty: number
  fines: number
  reimbursements: number
  discounts: number
  amountDue: number
}

export interface BillingPeriod {
  id: string
  referenceMonth: string
  status: BillingPeriodStatus
  publishedAt: string | null
  sharedAreaPercent: number
  kittyPerResident: number
  rent: number
  sharedExpenses: number
  totalExpenses: number
  occupancies: Occupancy[]
  expenses: Expense[]
  adjustments: Adjustment[]
  statementsArePreview: boolean
  statements: Statement[]
  totalDue: number
}

/** RFC 9457 error body returned by the API. */
export interface ProblemDetails {
  status?: number
  title?: string
  detail?: string
}
