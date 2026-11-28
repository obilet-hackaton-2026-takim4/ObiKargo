import { formatNumber } from './format'

/** Turkish labels of the OrderStatus values, in lifecycle order. */
export const ORDER_STATUS_OPTIONS = [
  { value: 'Paid', label: 'Teslim bekleniyor' },
  { value: 'Accepted', label: 'Teslim alındı' },
  { value: 'InTransit', label: 'Yolda' },
  { value: 'ReadyForPickup', label: 'Teslime hazır' },
  { value: 'Delivered', label: 'Teslim edildi' },
  { value: 'Cancelled', label: 'İptal edildi' },
] as const

const ORDER_STATUS_LABELS: Record<string, string> = Object.fromEntries(
  ORDER_STATUS_OPTIONS.map((option) => [option.value, option.label]),
)

const ORDER_STATUS_CLASSES: Record<string, string> = {
  Paid: 'bg-amber-50 text-amber-800 ring-amber-200',
  Accepted: 'bg-sky-50 text-sky-800 ring-sky-200',
  InTransit: 'bg-indigo-50 text-indigo-800 ring-indigo-200',
  ReadyForPickup: 'bg-violet-50 text-violet-800 ring-violet-200',
  Delivered: 'bg-emerald-50 text-emerald-800 ring-emerald-200',
  Cancelled: 'bg-slate-100 text-slate-600 ring-slate-200',
}

const PAYMENT_TYPE_LABELS: Record<string, string> = {
  Charge: 'İlk ödeme',
  ExtraCharge: 'Ek ücret',
  Refund: 'İade',
}

const PAYMENT_TYPE_CLASSES: Record<string, string> = {
  Charge: 'bg-indigo-50 text-indigo-800 ring-indigo-200',
  ExtraCharge: 'bg-amber-50 text-amber-800 ring-amber-200',
  Refund: 'bg-emerald-50 text-emerald-800 ring-emerald-200',
}

const PAYMENT_STATUS_LABELS: Record<string, string> = {
  Succeeded: 'Başarılı',
  Pending: 'Bekliyor',
  Failed: 'Başarısız',
}

const PAYMENT_STATUS_CLASSES: Record<string, string> = {
  Succeeded: 'bg-emerald-50 text-emerald-800 ring-emerald-200',
  Pending: 'bg-amber-50 text-amber-800 ring-amber-200',
  Failed: 'bg-red-50 text-red-800 ring-red-200',
}

const NEUTRAL_BADGE_CLASS = 'bg-slate-100 text-slate-700 ring-slate-200'

export function orderStatusLabel(status: string): string {
  return ORDER_STATUS_LABELS[status] ?? status
}

export function orderStatusBadgeClass(status: string): string {
  return ORDER_STATUS_CLASSES[status] ?? NEUTRAL_BADGE_CLASS
}

export function paymentTypeLabel(type: string): string {
  return PAYMENT_TYPE_LABELS[type] ?? type
}

export function paymentTypeBadgeClass(type: string): string {
  return PAYMENT_TYPE_CLASSES[type] ?? NEUTRAL_BADGE_CLASS
}

export function paymentStatusLabel(status: string): string {
  return PAYMENT_STATUS_LABELS[status] ?? status
}

export function paymentStatusBadgeClass(status: string): string {
  return PAYMENT_STATUS_CLASSES[status] ?? NEUTRAL_BADGE_CLASS
}

/** "13,5 kg · 18 desi"; "—" when both values are missing. */
export function formatMeasurement(kg: number | null | undefined, desi: number | null | undefined): string {
  const parts: string[] = []
  if (kg !== null && kg !== undefined) parts.push(`${formatNumber(kg)} kg`)
  if (desi !== null && desi !== undefined) parts.push(`${formatNumber(desi)} desi`)
  return parts.length > 0 ? parts.join(' · ') : '—'
}

/** Positive difference = extra charge, negative = refund. */
export function priceDifferenceClass(amount: number | null | undefined): string {
  if (amount === null || amount === undefined || amount === 0) return 'text-slate-600'
  return amount > 0 ? 'text-emerald-700' : 'text-red-700'
}

export function priceDifferenceLabel(amount: number | null | undefined): string {
  if (amount === null || amount === undefined) return 'Henüz ölçülmedi'
  if (amount === 0) return 'Fark yok'
  return amount > 0 ? 'Ek ücret' : 'İade'
}
