import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { LifeBuoy, Mail, MessageSquare, Package, Phone } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { api, getErrorMessage } from '../api/client'
import type { Paged, Ticket, UpdateTicketRequest } from '../api/types'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { Pagination } from '../components/Pagination'
import { EmptyState } from '../components/ui/EmptyState'
import { Field } from '../components/ui/Field'
import { Modal } from '../components/ui/Modal'
import { Segmented } from '../components/ui/Segmented'
import { SkeletonRows } from '../components/ui/Skeleton'
import { mutationErrorMessage } from '../lib/errors'
import { formatDateTime } from '../lib/format'
import { useDebouncedValue } from '../lib/useDebouncedValue'

type StatusFilter = 'Open' | 'InProgress' | 'Resolved' | ''

const PAGE_SIZE = 20

const STATUS: Record<string, { label: string; className: string }> = {
  Open: { label: 'Açık', className: 'bg-rose-50 text-rose-800 ring-rose-200' },
  InProgress: { label: 'İşlemde', className: 'bg-amber-50 text-amber-800 ring-amber-200' },
  Resolved: { label: 'Çözüldü', className: 'bg-emerald-50 text-emerald-800 ring-emerald-200' },
}

const SOURCE_LABELS: Record<string, string> = { Chat: 'Canlı destek', ContactForm: 'İletişim formu' }

function StatusBadge({ status }: { status: string }) {
  const entry = STATUS[status]
  return <Badge className={entry?.className ?? 'bg-slate-100 text-slate-700 ring-slate-200'}>{entry?.label ?? status}</Badge>
}

export function TicketsPage() {
  const { user } = useAuth()
  const [status, setStatus] = useState<StatusFilter>('Open')
  const [searchInput, setSearchInput] = useState('')
  const search = useDebouncedValue(searchInput.trim())
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<Ticket | null>(null)

  const ticketsQuery = useQuery({
    queryKey: ['admin', 'tickets', status, search, page],
    queryFn: ({ signal }) =>
      api.get<Paged<Ticket>>('/api/admin/tickets', { query: { status, search, page, pageSize: PAGE_SIZE }, signal }),
    placeholderData: keepPreviousData,
  })

  const data = ticketsQuery.data
  const columns = user?.isSiteAdmin ? 6 : 5

  return (
    <>
      <PageHeader title="Destek Talepleri" description="Canlı destekten ve iletişim formundan gelen talepler." />

      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <Segmented<StatusFilter>
          label="Talep durumu"
          value={status}
          onChange={(value) => {
            setStatus(value)
            setPage(1)
          }}
          options={[
            { value: 'Open', label: 'Açık' },
            { value: 'InProgress', label: 'İşlemde' },
            { value: 'Resolved', label: 'Çözüldü' },
            { value: '', label: 'Tümü' },
          ]}
        />
        <input
          type="search"
          value={searchInput}
          onChange={(e) => {
            setSearchInput(e.target.value)
            setPage(1)
          }}
          placeholder="Talep no, takip no, ad veya e-posta…"
          aria-label="Taleplerde ara"
          className="field-input w-full sm:w-80"
        />
      </div>

      {ticketsQuery.isError ? (
        <ErrorNotice message={getErrorMessage(ticketsQuery.error)} onRetry={() => void ticketsQuery.refetch()} />
      ) : (
        <div className="card overflow-hidden">
          <div className="overflow-x-auto">
            <table className="table-base">
              <thead>
                <tr>
                  <th scope="col">Talep</th>
                  <th scope="col">Konu</th>
                  <th scope="col">Gönderen</th>
                  {user?.isSiteAdmin && <th scope="col">Firma</th>}
                  <th scope="col">Tarih</th>
                  <th scope="col">Durum</th>
                </tr>
              </thead>
              <tbody>
                {ticketsQuery.isPending ? (
                  <SkeletonRows columns={columns} />
                ) : !data || data.items.length === 0 ? (
                  <tr>
                    <td colSpan={columns}>
                      <EmptyState
                        icon={LifeBuoy}
                        title={status === 'Open' ? 'Açık talep yok' : 'Talep bulunamadı'}
                        description="Müşteriler canlı destekten veya iletişim formundan talep açtığında burada görünür."
                      />
                    </td>
                  </tr>
                ) : (
                  data.items.map((ticket) => (
                    <tr key={ticket.id} className="table-row-link" onClick={() => setSelected(ticket)}>
                      <td className="whitespace-nowrap">
                        <button type="button" className="font-mono text-[13px] font-semibold text-brand-700 hover:underline">
                          {ticket.ticketNumber}
                        </button>
                        <span className="block text-xs text-slate-500">{SOURCE_LABELS[ticket.source] ?? ticket.source}</span>
                      </td>
                      <td className="max-w-80">
                        <span className="block truncate font-medium text-slate-900">{ticket.subject}</span>
                        <span className="block truncate text-xs text-slate-500">{ticket.message}</span>
                      </td>
                      <td className="whitespace-nowrap">
                        <span className="block text-slate-900">{ticket.fullName}</span>
                        <span className="block text-xs text-slate-500">{ticket.email}</span>
                      </td>
                      {user?.isSiteAdmin && <td className="whitespace-nowrap">{ticket.companyName ?? <span className="text-slate-400">Atanmamış</span>}</td>}
                      <td className="tabular whitespace-nowrap">{formatDateTime(ticket.createdAt)}</td>
                      <td>
                        <StatusBadge status={ticket.status} />
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
          {data && data.totalCount > 0 && (
            <div className="border-t border-slate-100 px-4 py-3">
              <Pagination page={page} pageSize={PAGE_SIZE} totalCount={data.totalCount} onPageChange={setPage} disabled={ticketsQuery.isFetching} />
            </div>
          )}
        </div>
      )}

      {selected && <TicketModal key={selected.id} ticket={selected} onClose={() => setSelected(null)} />}
    </>
  )
}

function TicketModal({ ticket, onClose }: { ticket: Ticket; onClose: () => void }) {
  const { hasPermission } = useAuth()
  const queryClient = useQueryClient()
  const canManage = hasPermission(Permissions.TicketsManage)
  const [status, setStatus] = useState(ticket.status)
  const [note, setNote] = useState(ticket.resolutionNote ?? '')

  const updateMutation = useMutation({
    mutationFn: (body: UpdateTicketRequest) => api.put<Ticket>(`/api/admin/tickets/${ticket.id}`, body),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'tickets'] })
      await queryClient.invalidateQueries({ queryKey: ['admin', 'dashboard'] })
      onClose()
    },
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    updateMutation.mutate({ status, resolutionNote: note })
  }

  return (
    <Modal
      open
      size="lg"
      onClose={onClose}
      title={ticket.subject}
      description={`${ticket.ticketNumber} · ${SOURCE_LABELS[ticket.source] ?? ticket.source} · ${formatDateTime(ticket.createdAt)}`}
      footer={
        canManage ? (
          <>
            <button type="button" className="btn btn-secondary" onClick={onClose}>
              Kapat
            </button>
            <button type="submit" form="ticket-form" className="btn btn-primary" disabled={updateMutation.isPending}>
              {updateMutation.isPending ? 'Kaydediliyor…' : 'Kaydet'}
            </button>
          </>
        ) : undefined
      }
    >
      <div className="space-y-5">
        <div className="flex flex-wrap gap-x-5 gap-y-2 text-sm text-slate-600">
          <span className="font-medium text-slate-900">{ticket.fullName}</span>
          <a href={`mailto:${ticket.email}`} className="inline-flex items-center gap-1.5 hover:text-brand-700">
            <Mail className="size-3.5" aria-hidden="true" /> {ticket.email}
          </a>
          {ticket.phone && (
            <span className="tabular inline-flex items-center gap-1.5">
              <Phone className="size-3.5" aria-hidden="true" /> {ticket.phone}
            </span>
          )}
          {ticket.trackingNumber && (
            <Link to={`/kargolar?takip=${encodeURIComponent(ticket.trackingNumber)}`} className="inline-flex items-center gap-1.5 font-mono text-brand-700 hover:underline">
              <Package className="size-3.5" aria-hidden="true" /> {ticket.trackingNumber}
            </Link>
          )}
        </div>

        <div className="rounded-xl bg-slate-50 p-4 ring-1 ring-slate-100">
          <p className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold tracking-wide text-slate-500 uppercase">
            <MessageSquare className="size-3.5" aria-hidden="true" /> Mesaj
          </p>
          <p className="text-sm whitespace-pre-line text-slate-800">{ticket.message}</p>
        </div>

        {canManage ? (
          <form id="ticket-form" onSubmit={submit} className="space-y-4">
            <div>
              <p className="field-label">Durum</p>
              <Segmented
                label="Durum"
                value={status}
                onChange={setStatus}
                options={[
                  { value: 'Open', label: 'Açık' },
                  { value: 'InProgress', label: 'İşlemde' },
                  { value: 'Resolved', label: 'Çözüldü' },
                ]}
              />
            </div>
            <Field label="Yanıt notu" htmlFor="ticket-note" hint="Çözüldü olarak kapatmak için gerekli. Müşteriye verilen yanıtı özetleyin.">
              <textarea
                id="ticket-note"
                rows={4}
                maxLength={4000}
                value={note}
                onChange={(e) => setNote(e.target.value)}
                className="field-input h-auto py-2"
              />
            </Field>
            {updateMutation.isError && (
              <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
                {mutationErrorMessage(updateMutation.error)}
              </p>
            )}
          </form>
        ) : (
          ticket.resolutionNote && (
            <div>
              <p className="field-label">Yanıt notu</p>
              <p className="text-sm text-slate-700">{ticket.resolutionNote}</p>
            </div>
          )
        )}
        {ticket.resolvedAt && <p className="text-xs text-slate-500">Çözülme: {formatDateTime(ticket.resolvedAt)}</p>}
      </div>
    </Modal>
  )
}
