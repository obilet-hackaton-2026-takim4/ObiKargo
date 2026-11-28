/**
 * Display formatters (Turkish locale).
 *
 * Trip times are always shown in Turkey time, regardless of where the visitor is,
 * because they describe when a bus is physically at a station.
 */
const LOCALE = 'tr-TR'
const TIME_ZONE = 'Europe/Istanbul'
const MISSING = '—'

const timeFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  hour: '2-digit',
  minute: '2-digit',
})

const dateFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  day: 'numeric',
  month: 'long',
  year: 'numeric',
})

const dateTimeFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  day: 'numeric',
  month: 'long',
  hour: '2-digit',
  minute: '2-digit',
})

const numberFormatter = new Intl.NumberFormat(LOCALE, { maximumFractionDigits: 2 })

function format(formatter: Intl.DateTimeFormat, iso: string | null | undefined): string {
  if (!iso) return MISSING
  const date = new Date(iso)
  return Number.isNaN(date.getTime()) ? MISSING : formatter.format(date)
}

/** "14:30" */
export function formatTime(iso: string | null | undefined): string {
  return format(timeFormatter, iso)
}

/** "28 Kasım 2026". Accepts ISO date-times and plain YYYY-MM-DD dates. */
export function formatDate(iso: string | null | undefined): string {
  return format(dateFormatter, iso)
}

/** "28 Kasım 14:30" */
export function formatDateTime(iso: string | null | undefined): string {
  return format(dateTimeFormatter, iso)
}

/** "₺1.250,50" */
export function formatPrice(amount: number, currency: string): string {
  return new Intl.NumberFormat(LOCALE, { style: 'currency', currency }).format(amount)
}

/** "12,5" */
export function formatNumber(value: number): string {
  return numberFormatter.format(value)
}

/** 330 -> "5 sa 30 dk" */
export function formatDuration(totalMinutes: number): string {
  const hours = Math.floor(totalMinutes / 60)
  const minutes = Math.round(totalMinutes % 60)
  if (hours === 0) return `${minutes} dk`
  return minutes === 0 ? `${hours} sa` : `${hours} sa ${minutes} dk`
}

/** Today's date in Turkey as YYYY-MM-DD (the format of <input type="date"> and the API). */
export function todayIsoDate(): string {
  // The en-CA locale formats dates as YYYY-MM-DD.
  return new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE }).format(new Date())
}
