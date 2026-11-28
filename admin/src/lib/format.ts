/**
 * Display formatters (Turkish locale, Turkey time).
 *
 * The API sends UTC ISO strings. Every timestamp is shown in Europe/Istanbul,
 * matching the customer-facing site.
 */
const LOCALE = 'tr-TR'
const TIME_ZONE = 'Europe/Istanbul'
const MISSING = '—'

const dateTimeFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

const longDateTimeFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

const numberFormatter = new Intl.NumberFormat(LOCALE, { maximumFractionDigits: 2 })
const moneyFormatter = new Intl.NumberFormat(LOCALE, { style: 'currency', currency: 'TRY' })

function format(formatter: Intl.DateTimeFormat, iso: string | null | undefined): string {
  if (!iso) return MISSING
  const date = new Date(iso)
  return Number.isNaN(date.getTime()) ? MISSING : formatter.format(date)
}

/** "28.11.2026 08:30" */
export function formatDateTime(iso: string | null | undefined): string {
  return format(dateTimeFormatter, iso)
}

/** "28 Kasım 2026 08:30" */
export function formatDateTimeLong(iso: string | null | undefined): string {
  return format(longDateTimeFormatter, iso)
}

/** "₺285,50" */
export function formatMoney(amount: number): string {
  return moneyFormatter.format(amount)
}

/** "+₺23,40" for a positive difference, "-₺10,00" for a negative one, "₺0,00" for zero. */
export function formatSignedMoney(amount: number): string {
  return amount > 0 ? `+${moneyFormatter.format(amount)}` : moneyFormatter.format(amount)
}

/** "13,5" */
export function formatNumber(value: number): string {
  return numberFormatter.format(value)
}

const timeFormatter = new Intl.DateTimeFormat(LOCALE, { timeZone: TIME_ZONE, hour: '2-digit', minute: '2-digit' })
const dateFormatter = new Intl.DateTimeFormat(LOCALE, { timeZone: TIME_ZONE, day: 'numeric', month: 'long', year: 'numeric' })
const shortDateFormatter = new Intl.DateTimeFormat(LOCALE, { timeZone: TIME_ZONE, day: 'numeric', month: 'short' })
const weekdayDateFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  weekday: 'long',
  day: 'numeric',
  month: 'long',
})
const todayFormatter = new Intl.DateTimeFormat(LOCALE, {
  timeZone: TIME_ZONE,
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  year: 'numeric',
})
const isoDayFormatter = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' })
const compactMoneyFormatter = new Intl.NumberFormat(LOCALE, {
  style: 'currency',
  currency: 'TRY',
  notation: 'compact',
  maximumFractionDigits: 1,
})
const wholeMoneyFormatter = new Intl.NumberFormat(LOCALE, { style: 'currency', currency: 'TRY', maximumFractionDigits: 0 })

/** "08:30" */
export function formatTime(iso: string | null | undefined): string {
  return format(timeFormatter, iso)
}

/** "28 Kasım 2026" */
export function formatDate(iso: string | null | undefined): string {
  return format(dateFormatter, iso)
}

/** A "yyyy-MM-dd" day from the API (DateOnly) at noon, so no time zone can move it to another day. */
function dayToDate(day: string): Date {
  return new Date(`${day}T12:00:00+03:00`)
}

/** "28 Kas" for a "2026-11-28" day. */
export function formatShortDay(day: string): string {
  return shortDateFormatter.format(dayToDate(day))
}

/** "Cumartesi, 28 Kasım" for a "2026-11-28" day. */
export function formatWeekdayDay(day: string): string {
  return weekdayDateFormatter.format(dayToDate(day))
}

/** "28 Kasım 2026 Cumartesi" for now, in Turkey. */
export function formatTodayLong(): string {
  return todayFormatter.format(new Date())
}

/** Today in Turkey as "yyyy-MM-dd" (the API's DateOnly format). */
export function todayIso(offsetDays = 0): string {
  return isoDayFormatter.format(new Date(Date.now() + offsetDays * 86_400_000))
}

/** "₺12,5 B" */
export function formatCompactMoney(amount: number): string {
  return compactMoneyFormatter.format(amount)
}

/** "₺12.345" */
export function formatWholeMoney(amount: number): string {
  return wholeMoneyFormatter.format(amount)
}

/** "6 sa 15 dk" */
export function formatDuration(fromIso: string, toIso: string): string {
  const minutes = Math.max(0, Math.round((new Date(toIso).getTime() - new Date(fromIso).getTime()) / 60_000))
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest} dk`
  return rest === 0 ? `${hours} sa` : `${hours} sa ${rest} dk`
}
