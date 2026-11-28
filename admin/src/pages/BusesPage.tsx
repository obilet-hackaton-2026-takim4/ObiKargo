import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Bus as BusIcon, Plus } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { api, getErrorMessage } from '../api/client'
import type { Bus, BusModel, SaveBusRequest, SetBusActiveRequest } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { CompanySelect } from '../components/CompanySelect'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { EmptyState } from '../components/ui/EmptyState'
import { Field } from '../components/ui/Field'
import { Modal } from '../components/ui/Modal'
import { Segmented } from '../components/ui/Segmented'
import { SkeletonBlock } from '../components/ui/Skeleton'
import { Switch } from '../components/ui/Switch'
import { mutationErrorMessage } from '../lib/errors'
import { formatNumber } from '../lib/format'

type Filter = 'all' | 'active' | 'passive'

export function BusesPage() {
  const { user } = useAuth()
  const isSiteAdmin = user?.isSiteAdmin === true
  const queryClient = useQueryClient()
  const [companyId, setCompanyId] = useState('')
  const [filter, setFilter] = useState<Filter>('all')
  const [creating, setCreating] = useState(false)

  const busesQuery = useQuery({
    queryKey: ['admin', 'buses', isSiteAdmin ? companyId : 'own'],
    queryFn: ({ signal }) => api.get<Bus[]>('/api/admin/buses', { query: { companyId }, signal }),
  })

  const toggleMutation = useMutation({
    mutationFn: ({ id, isActive }: { id: number; isActive: boolean }) =>
      api.post<Bus>(`/api/admin/buses/${id}/status`, { isActive } satisfies SetBusActiveRequest),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['admin', 'buses'] }),
  })

  const buses = busesQuery.data ?? []
  const shown = buses.filter((bus) => (filter === 'all' ? true : filter === 'active' ? bus.isActive : !bus.isActive))
  const activeCount = buses.filter((bus) => bus.isActive).length

  return (
    <>
      <PageHeader
        title="Otobüsler"
        description="Filodaki araçlar ve bagaj kapasiteleri. Pasif otobüse yeni sefer eklenemez."
        actions={
          <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
            <Plus className="size-4" aria-hidden="true" /> Otobüs ekle
          </button>
        }
      />

      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <Segmented<Filter>
          label="Otobüs durumu"
          value={filter}
          onChange={setFilter}
          options={[
            { value: 'all', label: 'Tümü', count: buses.length },
            { value: 'active', label: 'Aktif', count: activeCount },
            { value: 'passive', label: 'Pasif', count: buses.length - activeCount },
          ]}
        />
        {isSiteAdmin && (
          <div className="w-full sm:w-64">
            <CompanySelect id="bus-company" value={companyId} onChange={setCompanyId} emptyLabel="Tüm firmalar" />
          </div>
        )}
      </div>

      {toggleMutation.isError && (
        <p role="alert" className="mb-4 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
          {getErrorMessage(toggleMutation.error)}
        </p>
      )}

      {busesQuery.isError ? (
        <ErrorNotice message={getErrorMessage(busesQuery.error)} onRetry={() => void busesQuery.refetch()} />
      ) : busesQuery.isPending ? (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {Array.from({ length: 6 }, (_, i) => (
            <SkeletonBlock key={i} className="h-40" />
          ))}
        </div>
      ) : shown.length === 0 ? (
        <div className="card">
          <EmptyState icon={BusIcon} title="Otobüs bulunamadı" description="Filoya ilk otobüsü ekleyerek sefer oluşturmaya başlayın." />
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
          {shown.map((bus) => (
            <article key={bus.id} className={`card p-5 transition ${bus.isActive ? '' : 'opacity-70'}`}>
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="inline-flex items-center rounded-md border-2 border-slate-800 bg-white px-2 py-0.5 font-mono text-[15px] font-bold tracking-wide text-slate-900">
                    <span className="mr-1.5 rounded-sm bg-blue-700 px-1 text-[9px] leading-4 text-white">TR</span>
                    {bus.plateNumber}
                  </p>
                  <p className="mt-2 truncate text-sm font-semibold text-slate-900">
                    {bus.model.brand} {bus.model.model}
                  </p>
                  {isSiteAdmin && <p className="truncate text-xs text-slate-500">{bus.companyName}</p>}
                </div>
                <Badge
                  className={bus.isActive ? 'bg-emerald-50 text-emerald-800 ring-emerald-200' : 'bg-slate-100 text-slate-600 ring-slate-200'}
                >
                  {bus.isActive ? 'Aktif' : 'Pasif'}
                </Badge>
              </div>
              <dl className="tabular mt-4 grid grid-cols-3 gap-2 rounded-xl bg-slate-50 p-3 text-center">
                <div>
                  <dt className="text-[11px] text-slate-500">Koltuk</dt>
                  <dd className="text-sm font-semibold text-slate-900">{bus.model.seatCount}</dd>
                </div>
                <div>
                  <dt className="text-[11px] text-slate-500">Bagaj kg</dt>
                  <dd className="text-sm font-semibold text-slate-900">{formatNumber(bus.model.luggageCapacityKg)}</dd>
                </div>
                <div>
                  <dt className="text-[11px] text-slate-500">Bagaj desi</dt>
                  <dd className="text-sm font-semibold text-slate-900">{formatNumber(bus.model.luggageCapacityDesi)}</dd>
                </div>
              </dl>
              <div className="mt-4 flex justify-end">
                <Switch
                  label={bus.isActive ? 'Seferlere açık' : 'Seferlere kapalı'}
                  checked={bus.isActive}
                  disabled={toggleMutation.isPending}
                  onChange={(isActive) => toggleMutation.mutate({ id: bus.id, isActive })}
                />
              </div>
            </article>
          ))}
        </div>
      )}

      <CreateBusModal open={creating} onClose={() => setCreating(false)} />
    </>
  )
}

function CreateBusModal({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const [companyId, setCompanyId] = useState('')
  const [modelId, setModelId] = useState('')
  const [plate, setPlate] = useState('')

  const modelsQuery = useQuery({
    queryKey: ['admin', 'bus-models'],
    queryFn: ({ signal }) => api.get<BusModel[]>('/api/admin/bus-models', { signal }),
    staleTime: Infinity,
    enabled: open,
  })

  const createMutation = useMutation({
    mutationFn: (body: SaveBusRequest) => api.post<Bus>('/api/admin/buses', body),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'buses'] })
      setPlate('')
      setModelId('')
      onClose()
    },
  })

  const model = modelsQuery.data?.find((m) => String(m.id) === modelId)

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    createMutation.mutate({
      companyId: user?.isSiteAdmin && companyId ? Number(companyId) : null,
      busModelId: Number(modelId),
      plateNumber: plate.trim(),
    })
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="Otobüs ekle"
      description="Plaka benzersiz olmalıdır; küçük harf ve boşluklar düzeltilir."
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" form="create-bus" className="btn btn-primary" disabled={createMutation.isPending}>
            {createMutation.isPending ? 'Kaydediliyor…' : 'Otobüsü ekle'}
          </button>
        </>
      }
    >
      <form id="create-bus" onSubmit={submit} className="space-y-4">
        {user?.isSiteAdmin && (
          <Field label="Firma" htmlFor="new-bus-company">
            <CompanySelect id="new-bus-company" value={companyId} onChange={setCompanyId} emptyLabel="Firma seçin" required />
          </Field>
        )}
        <Field label="Plaka" htmlFor="new-bus-plate">
          <input
            id="new-bus-plate"
            required
            maxLength={16}
            placeholder="34 ABC 123"
            value={plate}
            onChange={(event) => setPlate(event.target.value)}
            className="field-input font-mono uppercase"
          />
        </Field>
        <Field label="Model" htmlFor="new-bus-model">
          <select id="new-bus-model" required value={modelId} onChange={(event) => setModelId(event.target.value)} className="field-input">
            <option value="">{modelsQuery.isPending ? 'Modeller yükleniyor…' : 'Model seçin'}</option>
            {(modelsQuery.data ?? []).map((m) => (
              <option key={m.id} value={m.id}>
                {m.brand} {m.model}
              </option>
            ))}
          </select>
        </Field>
        {model && (
          <p className="tabular rounded-xl bg-brand-50 px-3 py-2.5 text-sm text-brand-900 ring-1 ring-brand-100">
            {model.seatCount} koltuk · bagaj {formatNumber(model.luggageCapacityKg)} kg / {formatNumber(model.luggageCapacityDesi)} desi
          </p>
        )}
        {createMutation.isError && (
          <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
            {mutationErrorMessage(createMutation.error)}
          </p>
        )}
      </form>
    </Modal>
  )
}
