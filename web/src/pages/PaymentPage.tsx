import {
  ChevronUp,
  CreditCard,
  Lock,
  Package,
  Receipt,
  ShieldCheck,
  User,
  UserRoundCheck,
  X,
  type LucideIcon,
} from 'lucide-react'
import {
  useEffect,
  useRef,
  useState,
  type ChangeEvent,
  type FocusEvent,
  type FormEvent,
  type MouseEvent as ReactMouseEvent,
  type ReactNode,
} from 'react'
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router'
import { useCreateOrder, useInsuranceOptions } from '../api/queries'
import { ApiError } from '../api/client'
import type { CreateOrderRequest, InsuranceOption, TripSearchResult } from '../api/types'
import CheckoutSteps from '../components/CheckoutSteps'
import CompanyAvatar from '../components/CompanyAvatar'
import InsurancePicker from '../components/InsurancePicker'
import LegalDocumentModal from '../components/LegalDocumentModal'
import MeasurementNotice from '../components/MeasurementNotice'
import Notice from '../components/Notice'
import PageHeader from '../components/PageHeader'
import StatusMessage from '../components/StatusMessage'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import type { LegalSlug } from '../content/legal'
import { isCheckoutState, parseCheckoutQuery, type OrderConfirmationState } from '../lib/checkout'
import { getErrorMessage } from '../lib/errors'
import { formatDateTime, formatDuration, formatNumber, formatPrice, formatTime } from '../lib/format'
import { paths } from '../lib/paths'

/** The id shared by the payment form and the submit buttons outside of it (the mobile fixed bar). */
const PAYMENT_FORM_ID = 'payment-form'

/** Company, stop timeline and price breakdown, shared by the desktop sidebar and the mobile action sheet. */
function OrderSummaryDetails({
  trip,
  kg,
  desi,
  chosenInsurance,
  totalPrice,
}: {
  trip: TripSearchResult
  kg: number
  desi: number
  chosenInsurance: InsuranceOption[]
  totalPrice: number
}) {
  return (
    <>
      <div className="mt-4 flex items-center gap-3">
        <CompanyAvatar name={trip.company.name} size="sm" />
        <div className="min-w-0">
          <p className="truncate font-bold text-slate-900">{trip.company.name}</p>
          <p className="truncate text-xs text-slate-500">
            {trip.bus.brand} {trip.bus.model}
          </p>
        </div>
      </div>

      <ol className="mt-4 space-y-3 border-l-2 border-dashed border-slate-200 pl-4 text-sm">
        <li className="relative">
          <span aria-hidden="true" className="absolute top-1.5 -left-[23px] size-3 rounded-full bg-brand-600 ring-4 ring-white" />
          <p className="text-xs font-semibold text-slate-500">Teslim noktası (kalkış)</p>
          <p className="font-semibold text-slate-900">
            {formatTime(trip.fromStop.departureAt)} · {trip.fromStop.stationName}
          </p>
          <p className="text-slate-500">
            {trip.fromStop.districtName}, {trip.fromStop.cityName} · {formatDateTime(trip.fromStop.departureAt)}
          </p>
        </li>
        <li className="text-xs text-slate-500">{formatDuration(trip.durationMinutes)} yolculuk</li>
        <li className="relative">
          <span aria-hidden="true" className="absolute top-1.5 -left-[23px] size-3 rounded-full border-2 border-brand-600 bg-white ring-4 ring-white" />
          <p className="text-xs font-semibold text-slate-500">Varış noktası (tahmini)</p>
          <p className="font-semibold text-slate-900">
            {formatTime(trip.toStop.arrivalAt)} · {trip.toStop.stationName}
          </p>
          <p className="text-slate-500">
            {trip.toStop.districtName}, {trip.toStop.cityName} · {formatDateTime(trip.toStop.arrivalAt)}
          </p>
        </li>
      </ol>

      <dl className="mt-5 space-y-2 border-t border-slate-100 pt-4 text-sm">
        <div className="flex justify-between gap-4">
          <dt className="text-slate-500">Kargo (beyan)</dt>
          <dd className="font-semibold">
            {formatNumber(kg)} kg · {formatNumber(desi)} desi
          </dd>
        </div>
        <div className="flex justify-between gap-4">
          <dt className="text-slate-500">Kargo ücreti</dt>
          <dd className="font-semibold tabular-nums">{formatPrice(trip.price, trip.currency)}</dd>
        </div>
        {chosenInsurance.map((option) => (
          <div key={option.code} className="flex justify-between gap-4">
            <dt className="flex min-w-0 items-center gap-1.5 text-slate-500">
              <ShieldCheck className="size-4 shrink-0 text-emerald-600" aria-hidden="true" />
              {option.name}
            </dt>
            <dd className="font-semibold whitespace-nowrap tabular-nums">
              +{formatPrice(option.fee, option.currency)}
            </dd>
          </div>
        ))}
        <div className="flex items-baseline justify-between gap-4 border-t border-slate-100 pt-3">
          <dt className="font-semibold text-slate-900">Toplam</dt>
          <dd className="text-2xl font-extrabold text-slate-900 tabular-nums">
            {formatPrice(totalPrice, trip.currency)}
          </dd>
        </div>
      </dl>
    </>
  )
}

/**
 * The single consent checkbox covering all legal acceptances, rendered once above each of the
 * two pay buttons (desktop sidebar, mobile bar). Controlled so both copies stay in sync and the
 * legal document links open the popup instead of leaving the page.
 */
function AcceptanceCheckbox({
  id,
  checked,
  onChange,
  onOpenLegal,
  error,
  invalid,
}: {
  id: string
  checked: boolean
  onChange: (checked: boolean) => void
  onOpenLegal: (slug: LegalSlug) => void
  error: string | null
  invalid: boolean
}) {
  function legalLink(slug: LegalSlug, label: string) {
    return (
      <button type="button" className="link" onClick={() => onOpenLegal(slug)}>
        {label}
      </button>
    )
  }

  return (
    <div className="mb-3">
      <label
        htmlFor={id}
        className={`flex min-h-11 items-start gap-3 rounded-xl border p-3 text-sm text-slate-700 transition-colors hover:bg-slate-50 has-checked:border-brand-300 has-checked:bg-brand-50/50 ${
          invalid ? 'border-red-400 bg-red-50/40' : 'border-slate-200'
        }`}
      >
        <input
          id={id}
          type="checkbox"
          form={PAYMENT_FORM_ID}
          className="mt-0.5 size-5 shrink-0"
          checked={checked}
          onChange={(event) => onChange(event.target.checked)}
          aria-invalid={invalid || undefined}
          aria-describedby={invalid ? `${id}-error` : undefined}
          required
        />
        <span>
          {legalLink('kvkk', 'KVKK Aydınlatma Metni')}
          {'’ni, '}
          {legalLink('mesafeli-satis-sozlesmesi', 'Mesafeli Satış Sözleşmesi')}
          {'’ni ve '}
          {legalLink('tasima-kosullari', 'Taşıma Koşulları')}
          {
            '’nı okudum, kabul ediyorum; beyan ettiğim kg/desi gerçek ölçümden farklı çıkarsa ek ücret alınacağını ya da iade yapılacağını kabul ediyorum.'
          }
        </span>
      </label>
      <FieldError field={id} message={error} />
    </div>
  )
}


function text(data: FormData, name: string): string {
  const value = data.get(name)
  return typeof value === 'string' ? value.trim() : ''
}

/** "4111111111111111" -> "4111 1111 1111 1111" while typing. */
function formatCardNumberInput(event: ChangeEvent<HTMLInputElement>) {
  const digits = event.target.value.replace(/\D/g, '').slice(0, 19)
  event.target.value = digits.replace(/(\d{4})(?=\d)/g, '$1 ')
}

/** "1228" -> "12/28" while typing (the API expects MM/YY). */
function formatExpiryInput(event: ChangeEvent<HTMLInputElement>) {
  const digits = event.target.value.replace(/\D/g, '').slice(0, 4)
  event.target.value = digits.length > 2 ? `${digits.slice(0, 2)}/${digits.slice(2)}` : digits
}

/** "0(5XX) XXX XX XX" grouping: fixed trunk "0" + 3-digit operator code in parens + subscriber
 *  number split 3/2/2 (matches the field's mask/placeholder). */
const PHONE_DIGIT_COUNT = 11
/** Exactly matches a fully-filled mask (no "_" left), e.g. "0(555) 123 45 67". */
const PHONE_PATTERN = '0\\([0-9]{3}\\) [0-9]{3} [0-9]{2} [0-9]{2}'
// Where the Nth digit (0-based) lands in "0(555) 123 45 67": index 0 is the leading "0", 1-3 are
// the operator code inside the parens, 4-6/7-8/9-10 are the three subscriber groups — skipping
// over the literal "(", ")" and " " separators in between.
const PHONE_DIGIT_POSITIONS = [0, 2, 3, 4, 7, 8, 9, 11, 12, 14, 15]

/** Lays digits out into "0(5XX) XXX XX XX", padding any not-yet-typed digit with "_" so the user
 *  can see how many are still missing while typing. The leading "0" is drawn literally; `digits`
 *  still carries it as its first character to keep index math lined up with `formatPhoneInput`. */
function maskPhoneDigits(digits: string): string {
  const d = digits.padEnd(PHONE_DIGIT_COUNT, '_')
  return `0(${d.slice(1, 4)}) ${d.slice(4, 7)} ${d.slice(7, 9)} ${d.slice(9, 11)}`
}

/**
 * Keeps the Turkish mobile prefix "05" fixed (whatever the user types in its place is ignored)
 * and formats everything after it into "0(5xx) xxx xx xx", showing "_" placeholders for the
 * digits not typed yet.
 */
function formatPhoneInput(event: ChangeEvent<HTMLInputElement>) {
  const input = event.target
  const digits = input.value.replace(/\D/g, '')
  if (digits.length === 0) {
    input.value = ''
    return
  }
  const rest = digits.length > 2 ? digits.slice(2) : ''
  input.value = maskPhoneDigits(`05${rest}`.slice(0, PHONE_DIGIT_COUNT))
  // Rewriting `.value` resets the browser's own cursor to the end of the string. Left
  // uncorrected, Backspace from there (or from right after a group's trailing space) would
  // delete a "_"/" "/"(" /")" separator instead of a digit — which either gets redrawn right
  // back (deletion looks "stuck") or eats an extra digit on the next press ("bitişik
  // karakterleri siliyor"). Placing the cursor exactly after the last real digit keeps every
  // Backspace removing an actual digit, never a separator.
  positionPhoneCursor(input)
}

/** Moves the cursor to right after the last *digit* typed so far (never after a "(", ")", " " or
 *  "_" that merely formats the mask) — whether the field was just focused, clicked anywhere
 *  inside it, or just edited. */
function positionPhoneCursor(input: HTMLInputElement) {
  const filledCount = Math.min(input.value.replace(/\D/g, '').length, PHONE_DIGIT_POSITIONS.length)
  const position = filledCount === 0 ? 0 : PHONE_DIGIT_POSITIONS[filledCount - 1] + 1
  input.setSelectionRange(position, position)
}

function placePhoneCursor(input: HTMLInputElement) {
  if (input.value === '') input.value = maskPhoneDigits('05')
  positionPhoneCursor(input)
}

function handlePhoneFocus(event: FocusEvent<HTMLInputElement>) {
  placePhoneCursor(event.target)
}

/** Clicking (or tapping) anywhere in the field must not let the cursor land mid-mask — it always
 *  jumps back to the next empty digit, right after "0(5" to start with. */
function handlePhoneClick(event: ReactMouseEvent<HTMLInputElement>) {
  placePhoneCursor(event.currentTarget)
}

/** If the user leaves without typing anything beyond the auto-filled "05", drop it again so the
 *  field doesn't look filled in (and the placeholder/required check behave as if untouched). */
function handlePhoneBlur(event: FocusEvent<HTMLInputElement>) {
  const input = event.target
  if (input.value.replace(/\D/g, '') === '05') input.value = ''
}

function digitsOnly(event: ChangeEvent<HTMLInputElement>) {
  event.target.value = event.target.value.replace(/\D/g, '')
}

/** Required fields, in the order they appear on the page, so the first *visually* invalid one
 *  (not just the first one the browser happens to check) gets focused on a failed submit. */
const REQUIRED_FIELD_IDS = [
  'senderFullName',
  'senderPhone',
  'senderEmail',
  'receiverFullName',
  'receiverPhone',
  'receiverEmail',
  'cargoDescription',
  'cardHolder',
  'cardNumber',
  'cardExpiry',
  'cardCvv',
]

/** Shown under a field that failed client-side validation (no server round-trip yet). */
const REQUIRED_FIELD_MESSAGES: Record<string, string> = {
  senderFullName: 'Gönderici adını girin.',
  senderPhone: 'Geçerli bir telefon numarası girin.',
  senderEmail: 'Geçerli bir e-posta adresi girin.',
  receiverFullName: 'Alıcı adını girin.',
  receiverPhone: 'Geçerli bir telefon numarası girin.',
  receiverEmail: 'Geçerli bir e-posta adresi girin.',
  cargoDescription: 'Gönderi içeriğini tanımlayın.',
  cardHolder: 'Kart üzerindeki ismi girin.',
  cardNumber: 'Geçerli bir kart numarası girin.',
  cardExpiry: 'Son kullanma tarihini AA/YY biçiminde girin.',
  cardCvv: 'Geçerli bir CVV girin.',
}

/**
 * Scrolls a field into view and focuses it, clearing both the sticky header and (on mobile) the
 * fixed pay bar at the bottom, so the field a required-field error points to is never hidden
 * behind either of them.
 */
function scrollFieldIntoView(element: HTMLElement, footerHeight: number) {
  const header = document.querySelector('header')
  const margin = 16
  const topClearance = (header?.getBoundingClientRect().height ?? 0) + margin
  const bottomClearance = footerHeight + margin
  const rect = element.getBoundingClientRect()
  if (rect.top < topClearance || rect.bottom > window.innerHeight - bottomClearance) {
    const targetTop = window.scrollY + rect.top - topClearance
    window.scrollTo({ top: Math.max(targetTop, 0), behavior: 'smooth' })
  }
  element.focus({ preventScroll: true })
}

/** The consent checkbox is rendered twice (desktop sidebar, mobile bar); only one copy is ever
 *  visible at a given breakpoint, so that is the one to scroll to and focus. */
function getVisibleAcceptanceCheckbox(): HTMLElement | null {
  for (const id of ['acceptAll-desktop', 'acceptAll-mobile']) {
    const element = document.getElementById(id)
    if (element instanceof HTMLElement && element.offsetParent !== null) return element
  }
  return null
}

/** API validation key (normalized: lower case, no spaces) -> id of the form field it belongs to. */
const FIELD_BY_API_KEY: Record<string, string> = {
  'sender.fullname': 'senderFullName',
  'sender.phone': 'senderPhone',
  'sender.email': 'senderEmail',
  'receiver.fullname': 'receiverFullName',
  'receiver.phone': 'receiverPhone',
  'receiver.email': 'receiverEmail',
  'cargo.description': 'cargoDescription',
  'payment.cardholder': 'cardHolder',
  'payment.cardnumber': 'cardNumber',
  cardnumber: 'cardNumber',
  'payment.expiry': 'cardExpiry',
  'payment.cvv': 'cardCvv',
  acceptances: 'acceptances',
  insurance: 'insurance',
}

/** Splits the API's `errors` into messages per form field and the ones no field on this page owns. */
function mapFieldErrors(errors: Record<string, string[]> | undefined) {
  const byField: Record<string, string> = {}
  const unmapped: string[] = []
  for (const [key, messages] of Object.entries(errors ?? {})) {
    const message = messages[0]
    if (!message) continue
    const field = FIELD_BY_API_KEY[key.toLowerCase().replace(/[\s_]/g, '')]
    if (field) byField[field] ??= message
    else unmapped.push(message)
  }
  return { byField, unmapped }
}

/** The API's message for one field, linked to the input via `${field}-error`. */
function FieldError({ field, message }: { field: string; message: string | null }) {
  return message ? (
    <p id={`${field}-error`} className="field-error">
      {message}
    </p>
  ) : null
}

/** A titled card that groups one part of the form. */
function FormSection({ icon: Icon, title, children }: { icon: LucideIcon; title: string; children: ReactNode }) {
  return (
    <fieldset className="card min-w-0">
      <legend className="sr-only">{title}</legend>
      <h2 className="section-title mb-5" aria-hidden="true">
        <span className="flex size-9 items-center justify-center rounded-xl bg-brand-50 text-brand-700">
          <Icon className="size-5" />
        </span>
        {title}
      </h2>
      <div className="grid gap-4 sm:grid-cols-2">{children}</div>
    </fieldset>
  )
}

/**
 * DUMMY payment step: collects sender/receiver/card fields and the legal acceptances,
 * then creates the order. No real payment happens anywhere.
 *
 * Fields are uncontrolled with input masks and native validation; the API's validation
 * errors are mapped onto the matching fields, and a 409 ("no capacity left") offers a
 * return to the trip list.
 */
export default function PaymentPage() {
  useDocumentMeta(
    'Ödeme',
    'Gönderi bilgilerinizi girin, sözleşmeleri onaylayın ve siparişinizi tamamlayın.',
  )
  const location = useLocation()
  const navigate = useNavigate()
  const createOrder = useCreateOrder()
  const insuranceOptions = useInsuranceOptions()
  const [selectedInsurance, setSelectedInsurance] = useState<string[]>([])
  // Single consent checkbox covering all the legal acceptances; mirrored in two places (desktop
  // sidebar and mobile bar), so it is kept in React state instead of relying on each input's own
  // uncontrolled checked status.
  const [accepted, setAccepted] = useState(false)
  // Which legal document's popup is open, if any; its content opens over the page instead of
  // navigating away, so the filled-in form is not lost.
  const [legalModalSlug, setLegalModalSlug] = useState<LegalSlug | null>(null)
  // ids of required fields that failed client-side validation on the last submit attempt, and
  // whether the consent checkbox was still unchecked; both drive the red "invalid" styling and
  // are cleared again once a submit attempt passes.
  const [invalidFieldIds, setInvalidFieldIds] = useState<string[]>([])
  const [acceptanceInvalid, setAcceptanceInvalid] = useState(false)
  // On small screens the order summary lives in a fixed bottom bar; tapping it opens
  // this action sheet instead of the always-visible sidebar shown at lg and up.
  const [isSummarySheetOpen, setIsSummarySheetOpen] = useState(false)
  const [barHeight, setBarHeight] = useState(0)
  const barRef = useRef<HTMLDivElement>(null)

  // Measures the fixed bottom bar so the action sheet stops right above it (never covering
  // it) and the floating support button (--checkout-bar-h, read in SupportWidget) clears it too.
  useEffect(() => {
    const bar = barRef.current
    if (!bar) return
    const root = document.documentElement
    function sync() {
      const height = bar?.offsetHeight ?? 0
      setBarHeight(height)
      root.style.setProperty('--checkout-bar-h', `${height}px`)
    }
    sync()
    const observer = new ResizeObserver(sync)
    observer.observe(bar)
    return () => {
      observer.disconnect()
      root.style.removeProperty('--checkout-bar-h')
    }
  }, [])

  useEffect(() => {
    if (!isSummarySheetOpen) return
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') setIsSummarySheetOpen(false)
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [isSummarySheetOpen])

  // Hides the floating support launcher (see index.css) while the sheet is open, and brings it
  // back as soon as it closes or this page is left with the sheet still open.
  useEffect(() => {
    document.documentElement.toggleAttribute('data-hide-support-launcher', isSummarySheetOpen)
    return () => document.documentElement.removeAttribute('data-hide-support-launcher')
  }, [isSummarySheetOpen])

  // The selected trip arrives via router state from /seferler (the fast path); the same
  // selection is mirrored into the URL, which keeps it on a direct visit or a refresh.
  const [searchParams] = useSearchParams()
  const checkout = isCheckoutState(location.state)
    ? location.state
    : parseCheckoutQuery(searchParams)

  if (!checkout) {
    return (
      <div className="container-page py-8 sm:py-12">
        <PageHeader title="Ödeme" />
        <StatusMessage
          variant="empty"
          title="Önce bir sefer seçmelisiniz"
          action={
            <Link to={paths.home} className="btn btn-accent">
              Sefer ara
            </Link>
          }
        >
          Ödeme adımına, sefer sonuçlarından bir otobüs seçerek ulaşabilirsiniz.
        </StatusMessage>
      </div>
    )
  }

  const { trip, kg, desi } = checkout

  // The API's validation keys (e.g. "Sender.Email", "payment.cardNumber") map onto form fields and are
  // shown under them; anything else is shown in the general message, and 409 means the trip filled up meanwhile.
  const orderError = createOrder.error instanceof ApiError ? createOrder.error : null
  const fieldErrors = mapFieldErrors(orderError?.problem?.errors)
  // Server-side errors take priority; otherwise fall back to the client-side check's message for
  // a field that failed validation on the last submit attempt.
  const fieldError = (field: string): string | null =>
    fieldErrors.byField[field] ?? (invalidFieldIds.includes(field) ? (REQUIRED_FIELD_MESSAGES[field] ?? null) : null)
  const acceptancesError =
    fieldError('acceptances') ?? (acceptanceInvalid ? 'Devam etmeden önce onay kutusunu işaretleyin.' : null)
  const insuranceError = fieldError('insurance')
  // aria-invalid + aria-describedby for a field, pointing at its error line when there is one.
  const invalidProps = (field: string, hintId?: string) => {
    const hasError = fieldError(field) !== null
    const describedBy = [hintId, hasError ? `${field}-error` : null].filter(Boolean).join(' ')
    return { 'aria-invalid': hasError || undefined, 'aria-describedby': describedBy || undefined }
  }

  // Display only: the API adds the same fixed fees and returns the charged total.
  const chosenInsurance = (insuranceOptions.data ?? []).filter((option) => selectedInsurance.includes(option.code))
  const totalPrice = trip.price + chosenInsurance.reduce((sum, option) => sum + option.fee, 0)

  function toggleInsurance(code: string) {
    setSelectedInsurance((current) =>
      current.includes(code) ? current.filter((item) => item !== code) : [...current, code],
    )
  }
  const isNoCapacity = orderError?.status === 409

  // Clears a field's red "invalid" state as soon as it is fixed (not only on the next submit
  // attempt), by listening for input on the whole form instead of wiring every single field.
  function handleFormInput(event: FormEvent<HTMLFormElement>) {
    const target = event.target
    if (!(target instanceof HTMLInputElement) || !invalidFieldIds.includes(target.id)) return
    if (target.checkValidity()) {
      setInvalidFieldIds((current) => current.filter((id) => id !== target.id))
    }
  }

  function handleAcceptedChange(value: boolean) {
    setAccepted(value)
    if (value) setAcceptanceInvalid(false)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    // Custom validation, checked in the form's visual order, so the user is taken to the first
    // field that actually needs attention rather than whichever one the browser picks.
    const failedIds = REQUIRED_FIELD_IDS.filter((id) => {
      const element = document.getElementById(id)
      return element instanceof HTMLInputElement && !element.checkValidity()
    })
    setInvalidFieldIds(failedIds)
    if (failedIds.length > 0) {
      const element = document.getElementById(failedIds[0])
      if (element instanceof HTMLElement) scrollFieldIntoView(element, barHeight)
      return
    }

    setAcceptanceInvalid(!accepted)
    if (!accepted) {
      const checkbox = getVisibleAcceptanceCheckbox()
      if (checkbox) scrollFieldIntoView(checkbox, barHeight)
      return
    }

    const data = new FormData(event.currentTarget)
    // The receiver's e-mail is optional: the API is told about it only when it is filled in.
    const receiverEmail = text(data, 'receiverEmail')

    const order: CreateOrderRequest = {
      tripId: trip.tripId,
      fromStopId: trip.fromStop.stopId,
      toStopId: trip.toStop.stopId,
      cargo: { kg, desi, description: text(data, 'cargoDescription') },
      sender: {
        fullName: text(data, 'senderFullName'),
        phone: text(data, 'senderPhone'),
        email: text(data, 'senderEmail'),
      },
      receiver: {
        fullName: text(data, 'receiverFullName'),
        phone: text(data, 'receiverPhone'),
        ...(receiverEmail ? { email: receiverEmail } : {}),
      },
      payment: {
        cardHolder: text(data, 'cardHolder'),
        cardNumber: text(data, 'cardNumber'),
        expiry: text(data, 'cardExpiry'),
        cvv: text(data, 'cardCvv'),
      },
      // A single consent checkbox now covers all four documents at once.
      acceptances: {
        kvkk: accepted,
        distanceSales: accepted,
        cargoTerms: accepted,
        measurementDifference: accepted,
      },
      insurance: chosenInsurance.map((option) => option.code),
    }

    createOrder.mutate(order, {
      onSuccess: (response) => {
        const state: OrderConfirmationState = { order: response }
        // replace: going "back" from the confirmation must not land on a re-submittable form.
        navigate(paths.order(response.trackingNumber), { state, replace: true })
      },
      onError: (error) => {
        // Take the user to the first field the API rejected, so the message under it is seen.
        if (!(error instanceof ApiError)) return
        const firstField = Object.keys(mapFieldErrors(error.problem?.errors).byField)[0]
        const element = firstField ? document.getElementById(firstField) : null
        if (element instanceof HTMLElement) scrollFieldIntoView(element, barHeight)
      },
    })
  }

  return (
    <div className="container-page py-6 sm:py-10">
      <CheckoutSteps current={1} />
      <PageHeader title="Gönderi bilgileri ve ödeme">
        Bilgileri doldurun, sözleşmeleri onaylayın; takip numaranız hemen oluşsun.
      </PageHeader>

      <div className="grid items-start gap-6 lg:grid-cols-3 [&>*]:min-w-0">
        {/* At lg and up the summary is an always-visible sticky sidebar; below that it moves into the fixed bottom bar + action sheet. */}
        <div className="hidden lg:order-last lg:sticky lg:top-24 lg:block">
          <aside aria-labelledby="order-summary" className="card">
            <h2 id="order-summary" className="section-title">
              <Receipt className="size-5 text-brand-700" aria-hidden="true" />
              Sipariş özeti
            </h2>
            <OrderSummaryDetails trip={trip} kg={kg} desi={desi} chosenInsurance={chosenInsurance} totalPrice={totalPrice} />
            <p className="mt-3 text-xs text-slate-500">
              Seferi değiştirmek için{' '}
              <button type="button" className="link" onClick={() => navigate(-1)}>
                sonuçlara dönün
              </button>
              .
            </p>
          </aside>

          {/* Deliberately outside the summary card, so the pay button and its consent checkbox
              read as the next action, not part of the summary itself. */}
          <div className="mt-4">
            <AcceptanceCheckbox
              id="acceptAll-desktop"
              checked={accepted}
              onChange={handleAcceptedChange}
              onOpenLegal={setLegalModalSlug}
              error={acceptancesError}
              invalid={acceptanceInvalid}
            />
            <button
              type="submit"
              form={PAYMENT_FORM_ID}
              className="btn btn-accent btn-lg w-full text-lg"
              disabled={createOrder.isPending}
            >
              <Lock className="size-5" aria-hidden="true" />
              {createOrder.isPending
                ? 'Gönderi oluşturuluyor…'
                : `${formatPrice(totalPrice, trip.currency)} öde`}
            </button>
          </div>
        </div>

        <form
          id={PAYMENT_FORM_ID}
          onSubmit={handleSubmit}
          onInput={handleFormInput}
          noValidate
          className="space-y-5 lg:col-span-2"
        >
          <FormSection icon={User} title="Gönderici bilgileri">
            <div className="sm:col-span-2">
              <label htmlFor="senderFullName" className="field-label">
                Ad Soyad
              </label>
              <input id="senderFullName" name="senderFullName" className="field-input" autoComplete="name" maxLength={200} required {...invalidProps('senderFullName')} />
              <FieldError field="senderFullName" message={fieldError('senderFullName')} />
            </div>
            <div>
              <label htmlFor="senderPhone" className="field-label">
                Telefon
              </label>
              <input
                id="senderPhone"
                name="senderPhone"
                type="tel"
                inputMode="numeric"
                className="field-input"
                autoComplete="tel"
                placeholder="0(5xx) xxx xx xx"
                pattern={PHONE_PATTERN}
                title="0 ile başlayan 11 haneli numarayı eksiksiz girin"
                required
                onChange={formatPhoneInput}
                onFocus={handlePhoneFocus}
                onMouseUp={handlePhoneClick}
                onBlur={handlePhoneBlur}
                {...invalidProps('senderPhone')}
              />
              <FieldError field="senderPhone" message={fieldError('senderPhone')} />
            </div>
            <div>
              <label htmlFor="senderEmail" className="field-label">
                E-posta
              </label>
              <input
                id="senderEmail"
                name="senderEmail"
                type="email"
                className="field-input"
                autoComplete="email"
                {...invalidProps('senderEmail', 'senderEmail-hint')}
                maxLength={200}
                required
              />
              <p id="senderEmail-hint" className="field-hint">
                Takip numaranızı bu adrese göndeririz.
              </p>
              <FieldError field="senderEmail" message={fieldError('senderEmail')} />
            </div>
          </FormSection>

          <FormSection icon={UserRoundCheck} title="Alıcı bilgileri">
            <div>
              <label htmlFor="receiverFullName" className="field-label">
                Ad Soyad
              </label>
              <input id="receiverFullName" name="receiverFullName" className="field-input" autoComplete="off" maxLength={200} required {...invalidProps('receiverFullName')} />
              <FieldError field="receiverFullName" message={fieldError('receiverFullName')} />
            </div>
            <div>
              <label htmlFor="receiverPhone" className="field-label">
                Telefon
              </label>
              <input
                id="receiverPhone"
                name="receiverPhone"
                type="tel"
                inputMode="numeric"
                className="field-input"
                autoComplete="off"
                placeholder="0(5xx) xxx xx xx"
                pattern={PHONE_PATTERN}
                title="0 ile başlayan 11 haneli numarayı eksiksiz girin"
                required
                onChange={formatPhoneInput}
                onFocus={handlePhoneFocus}
                onMouseUp={handlePhoneClick}
                onBlur={handlePhoneBlur}
                {...invalidProps('receiverPhone')}
              />
              <FieldError field="receiverPhone" message={fieldError('receiverPhone')} />
            </div>
            <div>
              <label htmlFor="receiverEmail" className="field-label">
                Alıcı e-posta (isteğe bağlı)
              </label>
              <input
                id="receiverEmail"
                name="receiverEmail"
                type="email"
                className="field-input"
                autoComplete="off"
                {...invalidProps('receiverEmail', 'receiverEmail-hint')}
                maxLength={200}
              />
              <p id="receiverEmail-hint" className="field-hint">
                Doldurursanız takip numarasını alıcıya da göndeririz.
              </p>
              <FieldError field="receiverEmail" message={fieldError('receiverEmail')} />
            </div>
            <p className="field-hint -mt-2 sm:col-span-2">
              Alıcı, kargoyu varış durağından kimliği ve takip numarasıyla teslim alır.
            </p>
          </FormSection>

          <FormSection icon={Package} title="Kargo içeriği">
            <div className="sm:col-span-2">
              <label htmlFor="cargoDescription" className="field-label">
                Ne gönderiyorsunuz?
              </label>
              <input
                id="cargoDescription"
                name="cargoDescription"
                className="field-input"
                placeholder="Örn. kitap, kıyafet"
                {...invalidProps('cargoDescription', 'cargoDescription-hint')}
                required
              />
              <p id="cargoDescription-hint" className="field-hint">
                Yanıcı, patlayıcı ve bozulabilir içerikler taşınmaz.
              </p>
              <FieldError field="cargoDescription" message={fieldError('cargoDescription')} />
            </div>
          </FormSection>

          <InsurancePicker
            options={insuranceOptions.data}
            isLoading={insuranceOptions.isPending}
            selected={selectedInsurance}
            onToggle={toggleInsurance}
            error={insuranceError}
          />

          <FormSection icon={CreditCard} title="Kart bilgileri">
            <div className="sm:col-span-2">
              <Notice title="Bu bir demo ödeme ekranıdır">
                <p>
                  Gerçek bir tahsilat yapılmaz. Lütfen gerçek kart bilgilerinizi girmeyin; alanları
                  rastgele değerlerle doldurabilirsiniz.
                </p>
              </Notice>
            </div>
            {/* autoComplete="off" on purpose: do not invite the browser to fill in a real card. */}
            <div className="sm:col-span-2">
              <label htmlFor="cardHolder" className="field-label">
                Kart üzerindeki isim
              </label>
              <input id="cardHolder" name="cardHolder" className="field-input" autoComplete="off" maxLength={200} required {...invalidProps('cardHolder')} />
              <FieldError field="cardHolder" message={fieldError('cardHolder')} />
            </div>
            <div className="sm:col-span-2">
              <label htmlFor="cardNumber" className="field-label">
                Kart numarası
              </label>
              <div className="relative">
                <input
                  id="cardNumber"
                  name="cardNumber"
                  className="field-input pr-11 font-semibold tracking-wider tabular-nums placeholder:font-normal"
                  inputMode="numeric"
                  autoComplete="off"
                  placeholder="0000 0000 0000 0000"
                  minLength={14}
                  maxLength={23}
                  onChange={formatCardNumberInput}
                  required
                  {...invalidProps('cardNumber')}
                />
                <CreditCard className="pointer-events-none absolute top-1/2 right-3.5 size-5 -translate-y-1/2 text-slate-400" aria-hidden="true" />
              </div>
              <FieldError field="cardNumber" message={fieldError('cardNumber')} />
            </div>
            {/* Wrapped together so the two short fields sit side by side even below sm, instead of stacking. */}
            <div className="grid grid-cols-2 gap-4 sm:col-span-2">
              <div>
                <label htmlFor="cardExpiry" className="field-label">
                  Son kullanma (AA/YY)
                </label>
                <input
                  id="cardExpiry"
                  name="cardExpiry"
                  className="field-input tabular-nums"
                  inputMode="numeric"
                  autoComplete="off"
                  placeholder="AA/YY"
                  pattern="(0[1-9]|1[0-2])/[0-9]{2}"
                  title="Ay/Yıl biçiminde girin, örn. 12/28"
                  maxLength={5}
                  onChange={formatExpiryInput}
                  required
                  {...invalidProps('cardExpiry')}
                />
                <FieldError field="cardExpiry" message={fieldError('cardExpiry')} />
              </div>
              <div>
                <label htmlFor="cardCvv" className="field-label">
                  CVV
                </label>
                <input
                  id="cardCvv"
                  name="cardCvv"
                  className="field-input tabular-nums"
                  inputMode="numeric"
                  autoComplete="off"
                  placeholder="000"
                  pattern="[0-9]{3,4}"
                  title="Kartın arkasındaki 3 ya da 4 haneli kod"
                  maxLength={4}
                  onChange={digitsOnly}
                  required
                  {...invalidProps('cardCvv')}
                />
                <FieldError field="cardCvv" message={fieldError('cardCvv')} />
              </div>
            </div>
          </FormSection>

          <MeasurementNotice />

          {/* On lg and up the consent checkbox sits outside the summary card, next to the
              relocated pay button, instead of here. */}
          <div className="lg:hidden">
            <AcceptanceCheckbox
              id="acceptAll-mobile"
              checked={accepted}
              onChange={handleAcceptedChange}
              onOpenLegal={setLegalModalSlug}
              error={acceptancesError}
              invalid={acceptanceInvalid}
            />
          </div>

          {isNoCapacity ? (
            <StatusMessage
              variant="error"
              title="Bu seferde yer kalmadı"
              action={
                <button type="button" className="btn btn-accent" onClick={() => navigate(-1)}>
                  Sefer listesine dön
                </button>
              }
            >
              {getErrorMessage(createOrder.error)}
            </StatusMessage>
          ) : createOrder.isError ? (
            <StatusMessage variant="error" title="Sipariş oluşturulamadı">
              {fieldErrors.unmapped.length > 0
                ? fieldErrors.unmapped.join(' ')
                : getErrorMessage(createOrder.error)}
            </StatusMessage>
          ) : null}
        </form>
      </div>

      {/* Mobile/tablet: a collapsed order summary fixed to the bottom, pay button right under it. Tapping the
          summary row opens the full breakdown as an action sheet instead of the always-visible lg sidebar. */}
      <div ref={barRef} className="fixed inset-x-0 bottom-0 z-40 border-t border-slate-200 bg-white shadow-float lg:hidden">
        <button
          type="button"
          onClick={() => setIsSummarySheetOpen((open) => !open)}
          aria-haspopup="dialog"
          aria-expanded={isSummarySheetOpen}
          aria-controls="order-summary-sheet"
          className="focus-ring flex min-h-11 w-full items-center justify-between gap-3 px-4 py-2.5 text-left"
        >
          <span className="min-w-0">
            <span className="block text-xs font-semibold text-slate-500">Gönderi detayları</span>
            <span className="block truncate text-sm font-semibold text-slate-900">
              {trip.company.name} · {formatNumber(kg)} kg / {formatNumber(desi)} desi
            </span>
          </span>
          <span className="flex shrink-0 items-center gap-1.5">
            <span className="text-lg font-extrabold text-slate-900 tabular-nums">
              {formatPrice(totalPrice, trip.currency)}
            </span>
            <ChevronUp className="size-5 text-slate-400" aria-hidden="true" />
          </span>
        </button>

        <div className="border-t border-slate-100 px-4 pt-2 pb-[calc(0.75rem+env(safe-area-inset-bottom))]">
          <button
            type="submit"
            form={PAYMENT_FORM_ID}
            className="btn btn-accent btn-lg w-full text-lg"
            disabled={createOrder.isPending}
          >
            <Lock className="size-5" aria-hidden="true" />
            {createOrder.isPending
              ? 'Gönderi oluşturuluyor…'
              : `${formatPrice(totalPrice, trip.currency)} öde ve tamamla`}
          </button>
        </div>
      </div>

      {isSummarySheetOpen ? (
        // Bounded to the space above the bar (z-30, below the bar's z-40) so it opens behind
        // the bar and pay button instead of covering them; both stay visible and usable.
        <div className="fixed inset-x-0 top-0 z-30 flex items-end justify-center lg:hidden" style={{ bottom: barHeight }}>
          <button
            type="button"
            aria-label="Gönderi detaylarını kapat"
            className="animate-fade-in absolute inset-0 bg-slate-900/50"
            onClick={() => setIsSummarySheetOpen(false)}
          />
          <section
            id="order-summary-sheet"
            role="dialog"
            aria-modal="true"
            aria-labelledby="order-summary-sheet-title"
            className="animate-slide-up relative max-h-full w-full overflow-y-auto rounded-t-3xl bg-white p-4 shadow-float"
          >
            <div className="mx-auto mb-2 h-1.5 w-10 rounded-full bg-slate-200" aria-hidden="true" />
            <div className="mb-1 flex items-center justify-between gap-3">
              <h2 id="order-summary-sheet-title" className="section-title">
                <Receipt className="size-5 text-brand-700" aria-hidden="true" />
                Gönderi detayları
              </h2>
              <button
                type="button"
                onClick={() => setIsSummarySheetOpen(false)}
                aria-label="Kapat"
                className="icon-btn text-slate-500 hover:bg-slate-100"
              >
                <X className="size-5" aria-hidden="true" />
              </button>
            </div>
            <OrderSummaryDetails trip={trip} kg={kg} desi={desi} chosenInsurance={chosenInsurance} totalPrice={totalPrice} />
            <p className="mt-3 text-xs text-slate-500">
              Seferi değiştirmek için{' '}
              <button
                type="button"
                className="link"
                onClick={() => {
                  setIsSummarySheetOpen(false)
                  navigate(-1)
                }}
              >
                sonuçlara dönün
              </button>
              .
            </p>
          </section>
        </div>
      ) : null}

      {legalModalSlug ? <LegalDocumentModal slug={legalModalSlug} onClose={() => setLegalModalSlug(null)} /> : null}
    </div>
  )
}
