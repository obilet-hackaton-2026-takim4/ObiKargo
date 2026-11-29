import { Headset, MessageCircleQuestionMark, PackageSearch, SendHorizontal, Ticket, X } from 'lucide-react'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useSupportChat } from '../api/queries'
import type { ChatMessage } from '../api/types'
import ChatText from './ChatText'
import TicketForm from './TicketForm'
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
  const [isTicketFormVisible, setIsTicketFormVisible] = useState(false)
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
    setIsTicketFormVisible(true)
  }

  return (
    <>
      {isOpen ? (
        <section
          id="support-panel"
          aria-label="Destek sohbeti"
          className="animate-pop-in fixed inset-0 z-50 flex flex-col overflow-hidden bg-white sm:inset-auto sm:right-5 sm:bottom-24 sm:h-[min(36rem,calc(100dvh-8rem))] sm:w-96 sm:rounded-3xl sm:border sm:border-slate-200 sm:shadow-float"
        >
          <header className="flex items-center justify-between gap-3 bg-gradient-to-r from-brand-900 to-brand-700 pt-[calc(0.75rem+env(safe-area-inset-top))] pr-2 pb-3 pl-4 text-white sm:pt-3">
            <div className="flex items-center gap-3">
              <span className="relative flex size-10 items-center justify-center rounded-full bg-white/15">
                <Headset className="size-5" aria-hidden="true" />
                <span className="absolute right-0 bottom-0 size-2.5 rounded-full bg-emerald-400 ring-2 ring-brand-800" aria-hidden="true" />
              </span>
              <div>
                <h2 className="leading-tight font-bold">ObiKargo Destek</h2>
                <p className="text-xs text-brand-100">Genellikle hemen yanıt verir</p>
              </div>
            </div>
            <button
              type="button"
              onClick={() => setIsOpen(false)}
              aria-label="Destek sohbetini kapat"
              className="icon-btn text-white hover:bg-white/10"
            >
              <X className="size-5" aria-hidden="true" />
            </button>
          </header>

          <div className="flex-1 space-y-3 overflow-y-auto bg-slate-50 p-4 text-sm" aria-live="polite">
            <p className="max-w-[85%] rounded-2xl rounded-tl-sm bg-white px-3.5 py-2.5 text-slate-800 shadow-card">
              Merhaba! Gönderinizle ilgili sorunuzu yazın, yardımcı olalım. Takip numaranızı
              yazarsanız kargonuzun durumuna hemen bakarım.
            </p>

            {messages.map((message, index) => (
              <div
                key={index}
                className={`animate-fade-in max-w-[85%] rounded-2xl px-3.5 py-2.5 whitespace-pre-wrap ${
                  message.role === 'user'
                    ? 'ml-auto rounded-tr-sm bg-brand-700 text-white'
                    : 'rounded-tl-sm bg-white text-slate-800 shadow-card'
                }`}
              >
                {message.role === 'assistant' ? <ChatText text={message.content} /> : message.content}
                {message.trackingNumber ? (
                  <Link
                    to={paths.tracking(message.trackingNumber)}
                    className="focus-ring mt-2 flex items-center gap-2 rounded-xl border border-brand-100 bg-brand-50 px-3 py-2 font-semibold text-brand-800 hover:bg-brand-100"
                    onClick={() => setIsOpen(false)}
                  >
                    <PackageSearch className="size-4 shrink-0" aria-hidden="true" />
                    {message.trackingNumber} · Gönderi detayını aç
                  </Link>
                ) : null}
                {message.ticketNumber ? (
                  <span className="mt-1 block font-semibold">
                    Talep numaranız: {message.ticketNumber}
                  </span>
                ) : null}
              </div>
            ))}

            {chat.isPending ? (
              <p className="inline-flex items-center gap-1 rounded-2xl rounded-tl-sm bg-white px-3.5 py-3 shadow-card">
                <span className="sr-only">Yazıyor…</span>
                {[0, 150, 300].map((delay) => (
                  <span
                    key={delay}
                    aria-hidden="true"
                    className="size-1.5 animate-bounce rounded-full bg-slate-400"
                    style={{ animationDelay: `${delay}ms` }}
                  />
                ))}
              </p>
            ) : null}

            {chat.isError ? (
              <p role="alert" className="text-red-700">
                Mesaj gönderilemedi. {getErrorMessage(chat.error)}{' '}
                <button type="button" className="link" onClick={() => send(messages)}>
                  Tekrar dene
                </button>
              </p>
            ) : null}

            {isTicketFormVisible ? (
              <div className="rounded-2xl rounded-tl-sm bg-white p-3 shadow-card">
                <p className="mb-2 font-semibold text-slate-800">Destek talebi açın</p>
                <TicketForm
                  compact
                  onCancel={() => setIsTicketFormVisible(false)}
                  onCreated={(ticketNumber) => {
                    setMessages((current) => [
                      ...current,
                      {
                        role: 'assistant',
                        content: 'Destek talebiniz oluşturuldu. Ekibimiz en kısa sürede size dönecek.',
                        ticketNumber,
                      },
                    ])
                    setIsTicketFormVisible(false)
                  }}
                />
              </div>
            ) : null}

            <div ref={listEndRef} />
          </div>

          <form onSubmit={handleSubmit} className="flex gap-2 border-t border-slate-200 bg-white p-3">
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
              className="btn btn-primary min-h-12 px-3.5"
              disabled={chat.isPending || draft.trim() === ''}
              aria-label="Gönder"
            >
              <SendHorizontal className="size-5" aria-hidden="true" />
            </button>
          </form>

          <div className="border-t border-slate-100 bg-white px-3 pb-[calc(0.75rem+env(safe-area-inset-bottom))] text-center sm:pb-3">
            <button type="button" className="btn btn-ghost w-full" onClick={handleOpenTicket}>
              <Ticket className="size-4" aria-hidden="true" />
              Yanıt bulamadınız mı? Destek talebi açın
            </button>
          </div>
        </section>
      ) : null}

      <button
        id="support-launcher"
        type="button"
        onClick={() => setIsOpen((open) => !open)}
        aria-expanded={isOpen}
        aria-controls="support-panel"
        aria-label={isOpen ? 'Destek sohbetini kapat' : 'Destek sohbetini aç'}
        // bottom also adds --checkout-bar-h, a CSS var a page sets to the height of its own fixed bottom
        // bar (e.g. the checkout summary bar), so this floating button never overlaps it. 0px elsewhere.
        className={`focus-ring fixed right-[calc(1rem+env(safe-area-inset-right))] bottom-[calc(1rem+env(safe-area-inset-bottom)+var(--checkout-bar-h,0px))] z-40 size-14 items-center justify-center rounded-full bg-brand-700 text-white shadow-float transition-[background-color,transform] duration-150 hover:bg-brand-800 active:scale-95 sm:right-5 sm:bottom-[calc(1.25rem+var(--checkout-bar-h,0px))] ${isOpen ? 'hidden sm:inline-flex' : 'inline-flex'}`}
      >
        {isOpen ? (
          <X className="size-6" aria-hidden="true" />
        ) : (
          <MessageCircleQuestionMark className="size-6" aria-hidden="true" />
        )}
      </button>
    </>
  )
}
