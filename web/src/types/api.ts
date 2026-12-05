// Mirrors the .NET DTOs (camelCase JSON, enums as strings).

export type ExpenseCategory =
  | 'Rent' | 'Internet' | 'Electricity' | 'Water' | 'Housekeeping' | 'Security'
  | 'Pet' | 'Groceries' | 'Subscription' | 'Gas' | 'Maintenance' | 'Other'

export type BillingPeriodStatus = 'Open' | 'Published' | 'Closed'
export type AdjustmentType = 'Fine' | 'Discount'
export type ExpenseSource = 'Manual' | 'Recurring' | 'BankStatement' | 'Resident'
export type Direction = 'Debit' | 'Credit' | 'Yield'

export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
}

export interface Resident {
  id: string
  name: string
  isActive: boolean
  statementName: string | null
  /** Accepted an invite: signs in to the portal */
  hasAccess: boolean
}

export interface Room {
  id: string
  name: string
  score: number
  capacity: number
}

export interface RecurringExpense {
  id: string
  description: string
  category: ExpenseCategory
  defaultAmount: number | null
  isActive: boolean
}

export interface ImportRule {
  id: string
  pattern: string
  category: ExpenseCategory
  description: string | null
  ignore: boolean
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
  /** Rent this resident pays when the rule is "Fixed" */
  fixedAmount: number | null
  /** This resident's weight when splitting by weight */
  weight: number | null
}

export type RentSplitRule = 'RoomScore' | 'Equal' | 'Fixed' | 'Weight'
export type BillsSplitRule = 'Equal' | 'Weight' | 'Included'

export interface Expense {
  id: string
  category: ExpenseCategory
  description: string
  amount: number
  paidByResidentId: string | null
  paidByResidentName: string | null
  source: ExpenseSource
  externalReference: string | null
  recurringExpenseId: string | null
  paidOn: string | null
  paidFromPersonalAccount: boolean
}

export interface PendingExpense {
  recurringExpenseId: string
  description: string
  category: ExpenseCategory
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
  rentRule: RentSplitRule
  billsRule: BillsSplitRule
  rent: number
  sharedExpenses: number
  totalExpenses: number
  occupancies: Occupancy[]
  expenses: Expense[]
  pendingExpenses: PendingExpense[]
  adjustments: Adjustment[]
  statementsArePreview: boolean
  statements: Statement[]
  totalDue: number
  isSettled: boolean
}

export interface BankStatementLine {
  reference: string
  date: string
  type: string
  description: string
  amount: number
  direction: Direction
  suggestedCategory: ExpenseCategory | null
  suggestedDescription: string
  alreadyImported: boolean
  ignored: boolean
}

export interface BankStatement {
  format: string
  lines: BankStatementLine[]
}

export interface StatementMatch {
  reference: string
  date: string
  description: string
  amount: number
  matchedBy: 'Name' | 'Amount'
}

export interface Payment {
  id: string
  amount: number
  paidOn: string
  externalReference: string | null
  note: string | null
}

export interface ResidentSettlement {
  residentId: string
  residentName: string
  amountDue: number
  paid: number
  balance: number
  payments: Payment[]
  suggestion: StatementMatch | null
}

export interface BillSettlement {
  expenseId: string
  description: string
  category: ExpenseCategory
  amount: number
  paidOn: string | null
  paidFromPersonalAccount: boolean
  suggestion: StatementMatch | null
}

export interface Settlement {
  referenceMonth: string
  status: BillingPeriodStatus
  isSettled: boolean
  residents: ResidentSettlement[]
  bills: BillSettlement[]
  unmatchedLines: BankStatementLine[]
  ignoredLineCount: number
}

export interface CategoryAmount {
  category: ExpenseCategory
  amount: number
}

export interface MonthSummary {
  referenceMonth: string
  status: BillingPeriodStatus
  residentCount: number
  rent: number
  sharedExpenses: number
  totalExpenses: number
  totalDue: number
  averagePerResident: number
  byCategory: CategoryAmount[]
  /** Rent view: what residents pay plus what they advanced paying house bills. */
  collected: number
}

export interface ResidentHistory {
  residentId: string
  residentName: string
  months: { referenceMonth: string; amountDue: number }[]
}

export interface Dashboard {
  months: MonthSummary[]
  residents: ResidentHistory[]
  expenses: DashboardExpense[]
}

export interface DashboardExpense {
  referenceMonth: string
  description: string
  category: ExpenseCategory
  amount: number
  paidByResidentName: string | null
}

/** A distinct expense (description + category) across the whole history. */
export interface ExpenseDescription {
  description: string
  category: ExpenseCategory
  count: number
  total: number
  firstMonth: string
  lastMonth: string
}

export interface ResidentStayMonth {
  referenceMonth: string
  amountDue: number
  paid: number | null
}

export interface ResidentStay {
  residentId: string
  name: string
  isActive: boolean
  firstMonth: string
  lastMonth: string
  monthCount: number
  totalDue: number
  totalPaid: number
  months: ResidentStayMonth[]
}

export interface CashFlowMonth {
  referenceMonth: string
  status: BillingPeriodStatus
  in: number
  out: number
  net: number
  toPay: number
  balance: number
  /** False for imported months without expenses: payments only, kept out of the balance. */
  detailed: boolean
  /** Purchases residents paid themselves, discounted from their rent: part of both in and out. */
  advances: number
}

export interface CashFlow {
  months: CashFlowMonth[]
  balance: number
}

export type CashFlowKind = 'Payment' | 'Refund' | 'Bill' | 'PersonalAccount' | 'Advance' | 'ToPay'

export interface CashFlowLine {
  date: string | null
  who: string
  what: string
  amount: number
  kind: CashFlowKind
}

export interface CashFlowMonthDetail {
  summary: CashFlowMonth
  lines: CashFlowLine[]
}

export type ImportAction = 'Resident' | 'New' | 'House'

export interface ImportPreview {
  paymentsFrom: string | null
  paymentsTo: string | null
  expensesFrom: string | null
  expensesTo: string | null
  months: { referenceMonth: string; residentCount: number; totalPaid: number; expenseCount: number; totalExpenses: number; outcome: 'Closed' | 'Open' | 'Exists' }[]
  names: { name: string; monthCount: number; firstMonth: string | null; lastMonth: string | null; suggestedAction: ImportAction; suggestedResidentId: string | null; rentMonths: string[] }[]
  descriptions: { description: string; count: number; total: number; suggestedCategory: ExpenseCategory }[]
  warnings: string[]
  rooms: { name: string; score: number; capacity: number; residents: string[]; exists: boolean }[]
  sharedAreaPercent: number | null
  kittyPerResident: number | null
}

export interface ImportResult {
  closedMonths: number
  openMonths: number
  skippedMonths: string[]
  createdResidents: string[]
  warnings: string[]
}

// ---------- accounts and houses ----------

export type HouseRole = 'Treasurer' | 'Resident' | 'Guest'

export interface House {
  id: string
  name: string
  slug: string
  /** null when a platform admin sees a house they are not a member of */
  role: HouseRole | null
  memberCount: number
  /** "#rrggbb", or null for RepFin's default */
  primaryColor: string | null
  sidebarColor: string | null
  /** Pix residents pay to (null = no Pix in the bills) */
  pixKey: string | null
  pixReceiverName: string | null
  pixCity: string | null
  /** The platform admin turned on the old VaiDaNada spreadsheet importer for this house */
  legacySpreadsheetImport: boolean
}

export interface Me {
  id: string
  name: string
  email: string
  isPlatformAdmin: boolean
  status: 'Pending' | 'Active' | 'Blocked'
  houses: House[]
}

// ---------- resident portal ----------

export type PurchaseStatus = 'Pending' | 'Included' | 'Removed'

export interface Purchase {
  id: string
  residentId: string
  residentName: string
  description: string
  category: ExpenseCategory
  amount: number
  purchasedOn: string
  submittedAt: string
  status: PurchaseStatus
  /** month it went into */
  month: string | null
  removedAt: string | null
  removalReason: string | null
  removedByResident: boolean
}

export interface PortalMonth {
  month: string
  status: BillingPeriodStatus
  isPreview: boolean
  rentSubtotal: number
  kitty: number
  fines: number
  reimbursements: number
  discounts: number
  amountDue: number
  paid: number
  balance: number
  /** "Pix copia e cola" with what is still owed (while waiting for payments) */
  pixCode: string | null
  pixKey: string | null
}

export interface Portal {
  residentId: string
  name: string
  current: PortalMonth | null
  history: PortalMonth[]
  purchases: Purchase[]
  /** month a purchase sent now goes into; null = waits for the next month */
  purchasesGoTo: string | null
}
