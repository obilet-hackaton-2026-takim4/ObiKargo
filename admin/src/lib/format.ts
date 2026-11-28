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
