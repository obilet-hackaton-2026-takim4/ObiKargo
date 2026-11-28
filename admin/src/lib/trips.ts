/** Turkish labels and badge colours of TripStatus. */
const TRIP_STATUS: Record<string, { label: string; className: string }> = {
  Scheduled: { label: 'Planlandı', className: 'bg-sky-50 text-sky-800 ring-sky-200' },
  Departed: { label: 'Yolda', className: 'bg-brand-50 text-brand-800 ring-brand-200' },
  Completed: { label: 'Tamamlandı', className: 'bg-emerald-50 text-emerald-800 ring-emerald-200' },
  Cancelled: { label: 'İptal edildi', className: 'bg-slate-100 text-slate-600 ring-slate-200' },
}

export function tripStatusLabel(status: string): string {
  return TRIP_STATUS[status]?.label ?? status
}

export function tripStatusClass(status: string): string {
  return TRIP_STATUS[status]?.className ?? 'bg-slate-100 text-slate-700 ring-slate-200'
}
