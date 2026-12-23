import { apiRequest } from './client'
import type { VatRate } from './menu'
import type { PaymentMethod } from './orders'
import type { Role } from '@/config/roles'

export type TipGroup = 'Service' | 'Kitchen' | 'Bar'
export const TIP_GROUPS: readonly TipGroup[] = ['Service', 'Kitchen', 'Bar']

export interface ReportVatLine {
  rate: VatRate
  letter: string
  percent: number
  net: number
  vat: number
  gross: number
}

export interface PaymentMethodTotal {
  method: PaymentMethod
  count: number
  amount: number
  tips: number
}

/** What one person took in. Cash includes cash tips, so it matches what they hand over. */
export interface StaffTakings {
  userId: string
  fullName: string
  role: Role
  payments: number
  cash: number
  card: number
  tips: number
}

export interface TipGroupTotal {
  group: TipGroup
  /** Null on a saved day. */
  sharePercent: number | null
  amount: number
}

export interface TipPoolMember {
  userId: string
  fullName: string
  group: TipGroup
  worked: boolean
  amount: number
  editedByHand: boolean
}

export interface TipDistributionSave {
  savedBy: string
  /** Restaurant (Berlin) wall-clock time, without an offset. */
  savedAt: string
}

export interface TipDistribution {
  total: number
  /** Left over when nobody was ticked, or when tips came in after the day was saved. */
  undistributed: number
  groups: TipGroupTotal[]
  staff: TipPoolMember[]
  /** Null while this is only the calculated proposal. */
  saved: TipDistributionSave | null
}

export interface TipAmount {
  userId: string
  amount: number
}

export interface OrderLosses {
  count: number
  value: number
}

export type CheckStatus = 'Closed' | 'Cancelled' | 'Voided'
export type CheckPayment = 'Cash' | 'Card' | 'Split'

/** One order of the day. A cancelled or voided check shows the value of its items. */
export interface ReportCheck {
  orderId: string
  orderNumber: string
  /** Restaurant (Berlin) wall-clock time, without an offset. */
  closedAt: string
  tableNumber: number | null
  waiterName: string | null
  total: number
  paidBy: CheckPayment | null
  tip: number
  status: CheckStatus
}

export interface DailyReport {
  date: string
  closedOrders: number
  grossSales: number
  netSales: number
  averageCheck: number
  vat: ReportVatLine[]
  paymentsByMethod: PaymentMethodTotal[]
  tipTotal: number
  takingsByStaff: StaffTakings[]
  tipDistribution: TipDistribution
  cancelled: OrderLosses
  voided: OrderLosses
  /** Newest first. */
  checks: ReportCheck[]
}

/** Today's figures for the dashboard. A waiter gets only their own checks and no sales figures. */
export interface DaySummary {
  date: string
  checksSettled: number
  netSales: number | null
  averageCheck: number | null
}

export interface TipShares {
  servicePercent: number
  kitchenPercent: number
  barPercent: number
}

const BASE = '/api/reports'
const TIP_POOL = '/api/settings/tip-pool'

/** `worked` null leaves the ticks to the server: everyone who took a payment that day. */
function dailyQuery(date: string, worked: readonly string[] | null) {
  const params = new URLSearchParams({ date })
  for (const id of worked ?? []) params.append('worked', id)
  return params.toString()
}

export const reportsApi = {
  daily: (date: string, worked: readonly string[] | null, signal?: AbortSignal) =>
    apiRequest<DailyReport>(`${BASE}/daily?${dailyQuery(date, worked)}`, { signal }),
  saveTips: (date: string, staff: readonly TipAmount[]) =>
    apiRequest<TipDistribution>(`${BASE}/daily/${date}/tips`, { method: 'POST', body: { staff } }),
  reopenTips: (date: string) => apiRequest<void>(`${BASE}/daily/${date}/tips/reopen`, { method: 'POST' }),
  today: (signal?: AbortSignal) => apiRequest<DaySummary>(`${BASE}/today`, { signal }),
  tipShares: (signal?: AbortSignal) => apiRequest<TipShares>(TIP_POOL, { signal }),
  updateTipShares: (input: TipShares) => apiRequest<TipShares>(TIP_POOL, { method: 'PUT', body: input }),
}

export const reportKeys = {
  all: ['reports'] as const,
  daily: (date: string, worked: readonly string[] | null) => [...reportKeys.all, 'daily', date, worked ?? 'default'] as const,
  today: () => [...reportKeys.all, 'today'] as const,
  tipShares: () => [...reportKeys.all, 'tip-shares'] as const,
}
