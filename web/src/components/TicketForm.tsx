import { useState, type FormEvent } from 'react'
import { ApiError } from '../api/client'
import { useCreateTicket } from '../api/queries'
import { getErrorMessage } from '../lib/errors'

interface TicketFormProps {
  /** Called with the created ticket number (e.g. "DT-000123"). */
  onCreated?: (ticketNumber: string) => void
  /** Pre-fills the tracking number field when the customer already has one. */
  defaultTrackingNumber?: string
  /** Tighter layout for the chat widget. */
  compact?: boolean
  /** Renders a cancel link that calls back (used inside the chat widget). */
  onCancel?: () => void
}

/** Maps API validation keys ("TrackingNumber", "payment.cardNumber", ...) to our field names. */
const FIELD_KEY_ALIASES: Record<string, string> = {
  fullname: 'fullName',
  'sender.fullname': 'fullName',
  email: 'email',
  'sender.email': 'email',
  phone: 'phone',
  'sender.phone': 'phone',
  trackingnumber: 'trackingNumber',
  subject: 'subject',
  message: 'message',
}

function fieldErrorsFrom(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError)) return {}
  const result: Record<string, string> = {}
  for (const [key, messages] of Object.entries(error.problem?.errors ?? {})) {
    if (messages.length === 0) continue
    const normalized = key.toLowerCase().replace(/[\s_]/g, '')
    const field = FIELD_KEY_ALIASES[normalized] ?? FIELD_KEY_ALIASES[normalized.split('.').pop() ?? '']
    if (field && !result[field]) {
      result[field] = messages[0]
    }
  }

  return result
}

/** Reads a text field from submitted form data. */
function text(data: FormData, name: string): string {
  const value = data.get(name)
  return typeof value === 'string' ? value.trim() : ''
}

/**
 * The support ticket form ("open a ticket", C7 backend). Shared by the chat widget and the
 * contact page so both create tickets the exact same way.
 */
export default function TicketForm({ onCreated, defaultTrackingNumber, compact, onCancel }: TicketFormProps) {
  const createTicket = useCreateTicket()
  const [createdNumber, setCreatedNumber] = useState<string | null>(null)
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({})

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)

    createTicket.mutate(
      {
        fullName: text(data, 'fullName'),
        email: text(data, 'email'),
        phone: text(data, 'phone') || undefined,
        trackingNumber: text(data, 'trackingNumber') || undefined,
        subject: text(data, 'subject'),
        message: text(data, 'message'),
      },
      {
        onSuccess: (response) => {
          setFieldErrors({})
          setCreatedNumber(response.ticketNumber)
          onCreated?.(response.ticketNumber)
        },
        onError: (error) => {
          setFieldErrors(fieldErrorsFrom(error))
          if (!(error instanceof ApiError && error.problem?.errors)) {
            // Field-less failure (network, rate limit): keep the entered values by not resetting.
            setCreatedNumber(null)
          }
        },
      },
    )
  }

  if (createdNumber) {
    return (
      <div
        className={
          compact
            ? 'rounded-2xl rounded-tl-sm bg-emerald-50 px-3.5 py-3 text-slate-800 shadow-card'
            : 'card border-emerald-200 bg-emerald-50/60'
        }
        role="status"
      >
        <p className="font-semibold text-emerald-900">Destek talebiniz oluşturuldu.</p>
        <p className="mt-1 text-sm">
          Talep numaranız: <span className="font-bold">{createdNumber}</span>
        </p>
        <p className="mt-1 text-sm text-slate-600">
          Ekibimiz talebinizi inceleyip size e-posta ile dönecek. Acil durumlarda talep numaranızı
          destek sohbetinde paylaşabilirsiniz.
        </p>
        <button
          type="button"
          className="link mt-2 text-sm"
          onClick={() => {
            setCreatedNumber(null)
          }}
        >
          Yeni bir talep oluştur
        </button>
      </div>
    )
  }

  const error = (field: string) => fieldErrors[field]
  const spacing = compact ? 'space-y-2.5' : 'space-y-4'
  const globalError =
    createTicket.error && Object.keys(fieldErrors).length === 0 ? getErrorMessage(createTicket.error) : null

  return (
    <form onSubmit={handleSubmit} className={spacing} noValidate={compact}>
      {!compact ? (
        <p className="text-sm text-slate-600">
          Sorununuzu anlatın; ekibimiz talebinizi alır almaz incelemeye başlar.
        </p>
      ) : null}

      <div className={compact ? 'grid grid-cols-1 gap-2.5' : 'grid gap-4 sm:grid-cols-2'}>
        <div>
          <label htmlFor="ticket-fullName" className="field-label">
            Ad Soyad
          </label>
          <input
            id="ticket-fullName"
            name="fullName"
            className="field-input"
            autoComplete="name"
            maxLength={200}
            required
            aria-invalid={error('fullName') ? 'true' : undefined}
          />
          {error('fullName') ? <p className="field-error">{error('fullName')}</p> : null}
        </div>
        <div>
          <label htmlFor="ticket-email" className="field-label">
            E-posta
          </label>
          <input
            id="ticket-email"
            name="email"
            type="email"
            className="field-input"
            autoComplete="email"
            maxLength={200}
            required
            aria-invalid={error('email') ? 'true' : undefined}
          />
          {error('email') ? <p className="field-error">{error('email')}</p> : null}
        </div>
        <div>
          <label htmlFor="ticket-phone" className="field-label">
            Telefon <span className="font-normal text-slate-400">(isteğe bağlı)</span>
          </label>
          <input
            id="ticket-phone"
            name="phone"
            type="tel"
            className="field-input"
            autoComplete="tel"
            maxLength={32}
            aria-invalid={error('phone') ? 'true' : undefined}
          />
          {error('phone') ? <p className="field-error">{error('phone')}</p> : null}
        </div>
        <div>
          <label htmlFor="ticket-trackingNumber" className="field-label">
            Takip numarası <span className="font-normal text-slate-400">(isteğe bağlı)</span>
          </label>
          <input
            id="ticket-trackingNumber"
            name="trackingNumber"
            className="field-input font-mono"
            placeholder="OBK…"
            maxLength={20}
            defaultValue={defaultTrackingNumber}
            aria-describedby="ticket-trackingNumber-hint"
            aria-invalid={error('trackingNumber') ? 'true' : undefined}
          />
          {compact ? null : (
            <p id="ticket-trackingNumber-hint" className="field-hint">
              Varsa gönderinize ait numara; talebiniz doğru firmaya yönlenir.
            </p>
          )}
          {error('trackingNumber') ? <p className="field-error">{error('trackingNumber')}</p> : null}
        </div>
      </div>

      <div>
        <label htmlFor="ticket-subject" className="field-label">
          Konu
        </label>
        <input id="ticket-subject" name="subject" className="field-input" maxLength={200} required aria-invalid={error('subject') ? 'true' : undefined} />
        {error('subject') ? <p className="field-error">{error('subject')}</p> : null}
      </div>

      <div>
        <label htmlFor="ticket-message" className="field-label">
          Mesajınız
        </label>
        <textarea
          id="ticket-message"
          name="message"
          rows={compact ? 3 : 5}
          className="field-input"
          maxLength={4000}
          required
          aria-invalid={error('message') ? 'true' : undefined}
        />
        {error('message') ? <p className="field-error">{error('message')}</p> : null}
      </div>

      {globalError ? (
        <p role="alert" className="text-sm text-red-700">
          {globalError}
        </p>
      ) : null}

      <div className="flex items-center gap-3">
        <button type="submit" className="btn btn-primary" disabled={createTicket.isPending}>
          {createTicket.isPending ? 'Gönderiliyor…' : 'Talebi gönder'}
        </button>
        {onCancel ? (
          <button type="button" className="btn btn-ghost" onClick={onCancel} disabled={createTicket.isPending}>
            Vazgeç
          </button>
        ) : null}
      </div>
    </form>
  )
}
