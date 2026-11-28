import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Plus, Receipt } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { api, getErrorMessage } from '../api/client'
import type { SaveTariffRequest, Tariff } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { CompanySelect } from '../components/CompanySelect'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { EmptyState } from '../components/ui/EmptyState'
import { Field } from '../components/ui/Field'
import { Modal } from '../components/ui/Modal'
import { SkeletonRows } from '../components/ui/Skeleton'
import { Switch } from '../components/ui/Switch'
import { mutationErrorMessage } from '../lib/errors'
import { formatDateTime, formatMoney } from '../lib/format'

const kmFormatter = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY', maximumFractionDigits: 4 })

/** "yyyy-MM-ddTHH:mm" in Turkey time, for a datetime-local input. */
function toLocalInput(iso: string): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Europe/Istanbul',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).formatToParts(new Date(iso))
  const get = (type: string) => parts.find((p) => p.type === type)?.value ?? '00'
  return `${get('year')}-${get('month')}-${get('day')}T${get('hour')}:${get('minute')}`
}

export function TariffsPage() {
  const { user } = useAuth()
  const isSiteAdmin = user?.isSiteAdmin === true
  const [companyId, setCompanyId] = useState('')
  const [editing, setEditing] = useState<Tariff | 'new' | null>(null)

  const tariffsQuery = useQuery({
    queryKey: ['admin', 'tariffs', isSiteAdmin ? companyId : 'own'],
    queryFn: ({ signal }) => api.get<Tariff[]>('/api/admin/tariffs', { query: { companyId }, signal }),
  })

  const tariffs = tariffsQuery.data ?? []
  const active = !isSiteAdmin || companyId ? tariffs.find((t) => t.isActive) : undefined
  const columns = isSiteAdmin ? 8 : 7

  return (
    <>
      <PageHeader
        title="Tarifeler"
        description="Kargo fiyatı tarifeden hesaplanır. Bir tarifeyi aktif yapmak firmanın diğer tarifelerini pasife alır."
        actions={
          <button type="button" className="btn btn-primary" onClick={() => setEditing('new')}>
            <Plus className="size-4" aria-hidden="true" /> Yeni tarife
          </button>
        }
      />

      {isSiteAdmin && (
        <div className="mb-4 w-full sm:w-64">
          <CompanySelect id="tariff-company" value={companyId} onChange={setCompanyId} emptyLabel="Tüm firmalar" />
        </div>
      )}

      {active && (
        <div className="relative mb-6 overflow-hidden rounded-2xl bg-gradient-to-br from-brand-800 to-ink-900 p-6 text-white shadow-lg">
          <div className="absolute -top-16 -right-16 size-56 rounded-full bg-brand-500/20 blur-2xl" aria-hidden="true" />
          <p className="text-xs font-semibold tracking-wider text-brand-200 uppercase">Aktif tarife</p>
          <p className="mt-1 text-xl font-semibold">{active.name}</p>
          <p className="text-sm text-slate-300">{formatDateTime(active.validFrom)} itibarıyla geçerli</p>
          <dl className="tabular relative mt-5 grid gap-4 sm:grid-cols-3">
            <div className="rounded-xl bg-white/10 p-3 ring-1 ring-white/10">
              <dt className="text-xs text-slate-300">Sabit ücret</dt>
              <dd className="mt-0.5 text-lg font-semibold">{formatMoney(active.baseFee)}</dd>
            </div>
            <div className="rounded-xl bg-white/10 p-3 ring-1 ring-white/10">
              <dt className="text-xs text-slate-300">Birim (kg/desi) başına</dt>
              <dd className="mt-0.5 text-lg font-semibold">{formatMoney(active.pricePerUnit)}</dd>
            </div>
            <div className="rounded-xl bg-white/10 p-3 ring-1 ring-white/10">
              <dt className="text-xs text-slate-300">Birim × km başına</dt>
              <dd className="mt-0.5 text-lg font-semibold">{kmFormatter.format(active.pricePerUnitKm)}</dd>
            </div>
          </dl>
          <p className="relative mt-4 text-xs text-slate-300">
            Fiyat = sabit ücret + birim × birim fiyatı + birim × mesafe × km fiyatı. Birim, kg ile desiden büyük olanıdır.
          </p>
        </div>
      )}

      {tariffsQuery.isError ? (
        <ErrorNotice message={getErrorMessage(tariffsQuery.error)} onRetry={() => void tariffsQuery.refetch()} />
      ) : (
        <div className="card overflow-hidden">
          <div className="overflow-x-auto">
            <table className="table-base">
              <thead>
                <tr>
                  <th scope="col">Tarife</th>
                  {isSiteAdmin && <th scope="col">Firma</th>}
                  <th scope="col" className="text-right">
                    Sabit
                  </th>
                  <th scope="col" className="text-right">
                    Birim
                  </th>
                  <th scope="col" className="text-right">
                    Birim × km
                  </th>
                  <th scope="col">Geçerlilik</th>
                  <th scope="col">Durum</th>
                  <th scope="col">
                    <span className="sr-only">İşlem</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {tariffsQuery.isPending ? (
                  <SkeletonRows columns={columns} rows={4} />
                ) : tariffs.length === 0 ? (
                  <tr>
                    <td colSpan={columns}>
                      <EmptyState icon={Receipt} title="Henüz tarife yok" description="Satış yapabilmek için aktif bir tarife gerekir." />
                    </td>
                  </tr>
                ) : (
                  tariffs.map((tariff) => (
                    <tr key={tariff.id}>
                      <td className="font-medium text-slate-900">{tariff.name}</td>
                      {isSiteAdmin && <td className="whitespace-nowrap">{tariff.companyName}</td>}
                      <td className="tabular text-right">{formatMoney(tariff.baseFee)}</td>
                      <td className="tabular text-right">{formatMoney(tariff.pricePerUnit)}</td>
                      <td className="tabular text-right">{kmFormatter.format(tariff.pricePerUnitKm)}</td>
                      <td className="tabular whitespace-nowrap">{formatDateTime(tariff.validFrom)}</td>
                      <td>
                        <Badge
                          className={
                            tariff.isActive ? 'bg-emerald-50 text-emerald-800 ring-emerald-200' : 'bg-slate-100 text-slate-600 ring-slate-200'
                          }
                        >
                          {tariff.isActive ? 'Aktif' : 'Pasif'}
                        </Badge>
                      </td>
                      <td className="text-right">
                        <button type="button" className="btn btn-ghost btn-sm" onClick={() => setEditing(tariff)}>
                          <Pencil className="size-3.5" aria-hidden="true" /> Düzenle
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {editing && (
        <TariffModal
          key={editing === 'new' ? 'new' : editing.id}
          tariff={editing === 'new' ? null : editing}
          defaultCompanyId={companyId}
          onClose={() => setEditing(null)}
        />
      )}
    </>
  )
}

interface TariffModalProps {
  tariff: Tariff | null
  defaultCompanyId: string
  onClose: () => void
}

function TariffModal({ tariff, defaultCompanyId, onClose }: TariffModalProps) {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const [companyId, setCompanyId] = useState(defaultCompanyId)
  const [name, setName] = useState(tariff?.name ?? '')
  const [baseFee, setBaseFee] = useState(tariff ? String(tariff.baseFee) : '')
  const [perUnit, setPerUnit] = useState(tariff ? String(tariff.pricePerUnit) : '')
  const [perUnitKm, setPerUnitKm] = useState(tariff ? String(tariff.pricePerUnitKm) : '')
  const [validFrom, setValidFrom] = useState(() => toLocalInput(tariff?.validFrom ?? new Date().toISOString()))
  const [isActive, setIsActive] = useState(tariff?.isActive ?? true)

  const saveMutation = useMutation({
    mutationFn: (body: SaveTariffRequest) =>
      tariff ? api.put<Tariff>(`/api/admin/tariffs/${tariff.id}`, body) : api.post<Tariff>('/api/admin/tariffs', body),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'tariffs'] })
      onClose()
    },
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    saveMutation.mutate({
      companyId: user?.isSiteAdmin && companyId ? Number(companyId) : null,
      name: name.trim(),
      baseFee: Number(baseFee),
      pricePerUnit: Number(perUnit),
      pricePerUnitKm: Number(perUnitKm),
      validFrom: new Date(`${validFrom}:00+03:00`).toISOString(),
      isActive,
    })
  }

  return (
    <Modal
      open
      onClose={onClose}
      title={tariff ? 'Tarifeyi düzenle' : 'Yeni tarife'}
      description={tariff && user?.isSiteAdmin ? tariff.companyName : undefined}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" form="tariff-form" className="btn btn-primary" disabled={saveMutation.isPending}>
            {saveMutation.isPending ? 'Kaydediliyor…' : 'Kaydet'}
          </button>
        </>
      }
    >
      <form id="tariff-form" onSubmit={submit} className="space-y-4">
        {user?.isSiteAdmin && !tariff && (
          <Field label="Firma" htmlFor="tariff-form-company">
            <CompanySelect id="tariff-form-company" value={companyId} onChange={setCompanyId} emptyLabel="Firma seçin" required />
          </Field>
        )}
        <Field label="Tarife adı" htmlFor="tariff-name">
          <input id="tariff-name" required maxLength={200} value={name} onChange={(e) => setName(e.target.value)} className="field-input" placeholder="Standart Tarife" />
        </Field>
        <div className="grid gap-4 sm:grid-cols-3">
          <Field label="Sabit ücret (₺)" htmlFor="tariff-base">
            <input id="tariff-base" type="number" required min={0} step="0.01" value={baseFee} onChange={(e) => setBaseFee(e.target.value)} className="field-input tabular" />
          </Field>
          <Field label="Birim fiyatı (₺)" htmlFor="tariff-unit">
            <input id="tariff-unit" type="number" required min={0} step="0.01" value={perUnit} onChange={(e) => setPerUnit(e.target.value)} className="field-input tabular" />
          </Field>
          <Field label="Birim × km (₺)" htmlFor="tariff-km">
            <input id="tariff-km" type="number" required min={0} step="0.0001" value={perUnitKm} onChange={(e) => setPerUnitKm(e.target.value)} className="field-input tabular" />
          </Field>
        </div>
        <p className="rounded-xl bg-slate-50 px-3 py-2.5 text-xs text-slate-600 ring-1 ring-slate-100">
          Fiyat = sabit ücret + birim × birim fiyatı + birim × mesafe (km) × km fiyatı. Birim, kg ile desiden büyük olanıdır.
          Satılmış siparişler satış anındaki tarifeyle kalır.
        </p>
        <div className="grid items-end gap-4 sm:grid-cols-2">
          <Field label="Geçerlilik başlangıcı" htmlFor="tariff-valid">
            <input id="tariff-valid" type="datetime-local" required value={validFrom} onChange={(e) => setValidFrom(e.target.value)} className="field-input" />
          </Field>
          <div className="pb-2">
            <Switch label="Aktif tarife" checked={isActive} onChange={setIsActive} />
          </div>
        </div>
        {saveMutation.isError && (
          <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
            {mutationErrorMessage(saveMutation.error)}
          </p>
        )}
      </form>
    </Modal>
  )
}
