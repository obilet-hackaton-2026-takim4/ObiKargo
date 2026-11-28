import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useSupportChat } from '../api/queries'
import type { ChatMessage } from '../api/types'
import { getErrorMessage } from '../lib/errors'
import { paths } from '../lib/paths'

/** A chat message plus the optional extras the API attaches to an assistant reply. */
interface WidgetMessage extends ChatMessage {
  trackingNumber?: string
  ticketNumber?: string
}

function createSessionId(): string {
  // crypto.randomUUID only exists in secure contexts (https / localhost); the fallback
  // keeps the widget working when the dev server is opened from a phone over plain http.
  return typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`
}

function toChatMessages(messages: WidgetMessage[]): ChatMessage[] {
  return messages.map(({ role, content }) => ({ role, content }))
}

/**
 * Floating support chat (UI shell).
 * The conversation lives in component state only, so it resets on a full page reload.
 */
export default function SupportWidget() {
  const [isOpen, setIsOpen] = useState(false)
  const [sessionId] = useState(createSessionId)
  const [messages, setMessages] = useState<WidgetMessage[]>([])
  const [draft, setDraft] = useState('')
  const [isTicketStubVisible, setIsTicketStubVisible] = useState(false)
  const chat = useSupportChat()
  const listEndRef = useRef<HTMLDivElement>(null)

  // Keep the newest message in view.
  useEffect(() => {
    listEndRef.current?.scrollIntoView({ block: 'end' })
  }, [messages, chat.isPending, isOpen])

  function send(conversation: WidgetMessage[]) {
    chat.mutate(
      { sessionId, messages: toChatMessages(conversation) },
      {
        onSuccess: (response) => {
          setMessages((current) => [
            ...current,
            {
              role: 'assistant',
              content: response.reply,
              trackingNumber: response.tracking?.trackingNumber,
              ticketNumber: response.ticketNumber ?? undefined,
            },
          ])
        },
      },
    )
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const content = draft.trim()
    if (!content || chat.isPending) return

    const conversation: WidgetMessage[] = [...messages, { role: 'user', content }]
    setMessages(conversation)
    setDraft('')
    send(conversation)
  }

  function handleOpenTicket() {
    // TODO: replace this stub with a real ticket form wired to useCreateTicket()
    // (fullName, email, phone?, trackingNumber?, subject, message).
    setIsTicketStubVisible(true)
  }

  return (
    <>
      {isOpen ? (
        <section
          id="support-panel"
          aria-label="Destek sohbeti"
          className="fixed inset-x-3 bottom-20 z-40 flex max-h-[min(32rem,calc(100dvh-7rem))] flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-xl sm:inset-x-auto sm:right-4 sm:w-96"
        >
          <header className="flex items-center justify-between bg-brand-700 py-1 pr-1 pl-4 text-white">
            <h2 className="font-semibold">ObiKargo Destek</h2>
            <button
              type="button"
              onClick={() => setIsOpen(false)}
              aria-label="Destek sohbetini kapat"
              className="inline-flex size-11 items-center justify-center rounded-lg text-xl hover:bg-white/10"
            >
              ×
            </button>
          </header>

          <div className="flex-1 space-y-3 overflow-y-auto p-4 text-sm" aria-live="polite">
            <p className="max-w-[85%] rounded-2xl rounded-tl-sm bg-slate-100 px-3 py-2 text-slate-800">
              Merhaba! Gönderinizle ilgili sorunuzu yazın, yardımcı olalım.
            </p>

            {messages.map((message, index) => (
              <div
                key={index}
                className={`max-w-[85%] rounded-2xl px-3 py-2 whitespace-pre-wrap ${
                  message.role === 'user'
                    ? 'ml-auto rounded-tr-sm bg-brand-700 text-white'
                    : 'rounded-tl-sm bg-slate-100 text-slate-800'
                }`}
              >
                {message.content}
                {message.trackingNumber ? (
                  <Link
                    to={paths.tracking(message.trackingNumber)}
                    className="link mt-1 block"
                    onClick={() => setIsOpen(false)}
                  >
                    Gönderi detayını aç
                  </Link>
                ) : null}
                {message.ticketNumber ? (
                  <span className="mt-1 block font-semibold">
                    Talep numaranız: {message.ticketNumber}
                  </span>
                ) : null}
              </div>
            ))}

            {chat.isPending ? <p className="text-slate-500">Yazıyor…</p> : null}

            {chat.isError ? (
              <p role="alert" className="text-red-700">
                Mesaj gönderilemedi. {getErrorMessage(chat.error)}{' '}
                <button type="button" className="link" onClick={() => send(messages)}>
                  Tekrar dene
                </button>
              </p>
            ) : null}

            {isTicketStubVisible ? (
              <p className="rounded-lg border border-dashed border-slate-300 p-3 text-slate-600">
                Destek talebi formu yakında burada olacak.
              </p>
            ) : null}

            <div ref={listEndRef} />
          </div>

          <form onSubmit={handleSubmit} className="flex gap-2 border-t border-slate-200 p-3">
            <label htmlFor="support-message" className="sr-only">
              Mesajınız
            </label>
            <input
              id="support-message"
              className="field-input"
              placeholder="Mesajınızı yazın…"
              autoComplete="off"
              value={draft}
              onChange={(event) => setDraft(event.target.value)}
            />
            <button
              type="submit"
              className="btn btn-primary"
              disabled={chat.isPending || draft.trim() === ''}
            >
              Gönder
            </button>
          </form>

          <div className="border-t border-slate-200 px-3 py-2 text-center">
            <button type="button" className="btn btn-secondary w-full" onClick={handleOpenTicket}>
              Talep aç
            </button>
          </div>
        </section>
      ) : null}

      <button
        type="button"
        onClick={() => setIsOpen((open) => !open)}
        aria-expanded={isOpen}
        aria-controls="support-panel"
        className="fixed right-4 bottom-4 z-40 inline-flex h-12 items-center gap-2 rounded-full bg-brand-700 px-5 text-sm font-semibold text-white shadow-lg hover:bg-brand-800 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand-700"
      >
        {isOpen ? 'Kapat' : 'Destek'}
      </button>
    </>
  )
}
