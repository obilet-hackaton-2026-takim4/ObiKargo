import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Building2, Pencil, Plus } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { api, getErrorMessage } from '../api/client'
import type { Company, SaveCompanyRequest } from '../api/types'
import { Badge } from '../components/Badge'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { EmptyState } from '../components/ui/EmptyState'
import { Field } from '../components/ui/Field'
import { Modal } from '../components/ui/Modal'
import { SkeletonRows } from '../components/ui/Skeleton'
import { Switch } from '../components/ui/Switch'
import { initials } from '../layout/initials'
import { mutationErrorMessage } from '../lib/errors'
import { formatDate } from '../lib/format'

export function CompaniesPage() {
  const [editing, setEditing] = useState<Company | 'new' | null>(null)
  const [search, setSearch] = useState('')

  const companiesQuery = useQuery({
    queryKey: ['admin', 'companies'],
    queryFn: ({ signal }) => api.get<Company[]>('/api/admin/companies', { signal }),
  })

  const term = search.trim().toLocaleLowerCase('tr-TR')
  const companies = (companiesQuery.data ?? []).filter((c) => !term || c.name.toLocaleLowerCase('tr-TR').includes(term))

  return (
    <>
      <PageHeader
        title="Firmalar"
        description="Platformdaki otobüs firmaları. Pasif firmanın seferleri müşteri aramasında görünmez."
        actions={
          <button type="button" className="btn btn-primary" onClick={() => setEditing('new')}>
            <Plus className="size-4" aria-hidden="true" /> Firma ekle
          </button>
        }
      />

      <div className="mb-4 w-full sm:w-72">
        <input
          type="search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Firma ara…"
          aria-label="Firma ara"
          className="field-input"
        />
      </div>

      {companiesQuery.isError ? (
        <ErrorNotice message={getErrorMessage(companiesQuery.error)} onRetry={() => void companiesQuery.refetch()} />
      ) : (
        <div className="card overflow-hidden">
          <div className="overflow-x-auto">
            <table className="table-base">
              <thead>
                <tr>
                  <th scope="col">Firma</th>
                  <th scope="col">Telefon</th>
                  <th scope="col" className="text-right">
                    Otobüs
                  </th>
                  <th scope="col">Kayıt</th>
                  <th scope="col">Durum</th>
                  <th scope="col">
                    <span className="sr-only">İşlem</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {companiesQuery.isPending ? (
                  <SkeletonRows columns={6} />
                ) : companies.length === 0 ? (
                  <tr>
                    <td colSpan={6}>
                      <EmptyState icon={Building2} title="Firma bulunamadı" />
                    </td>
                  </tr>
                ) : (
                  companies.map((company) => (
                    <tr key={company.id}>
                      <td>
                        <div className="flex items-center gap-3">
                          <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-brand-50 text-xs font-bold text-brand-800 ring-1 ring-brand-100">
                            {initials(company.name)}
                          </span>
                          <div className="min-w-0">
                            <p className="font-medium text-slate-900">{company.name}</p>
                            <p className="font-mono text-xs text-slate-500">{company.slug}</p>
                          </div>
                        </div>
                      </td>
                      <td className="tabular whitespace-nowrap">{company.phone ?? '—'}</td>
                      <td className="tabular text-right">{company.busCount}</td>
                      <td className="whitespace-nowrap">{formatDate(company.createdAt)}</td>
                      <td>
                        <Badge
                          className={company.isActive ? 'bg-emerald-50 text-emerald-800 ring-emerald-200' : 'bg-slate-100 text-slate-600 ring-slate-200'}
                        >
                          {company.isActive ? 'Aktif' : 'Pasif'}
                        </Badge>
                      </td>
                      <td className="text-right">
                        <button type="button" className="btn btn-ghost btn-sm" onClick={() => setEditing(company)}>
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
        <CompanyModal key={editing === 'new' ? 'new' : editing.id} company={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />
      )}
    </>
  )
}

function CompanyModal({ company, onClose }: { company: Company | null; onClose: () => void }) {
  const queryClient = useQueryClient()
  const [name, setName] = useState(company?.name ?? '')
  const [phone, setPhone] = useState(company?.phone ?? '')
  const [isActive, setIsActive] = useState(company?.isActive ?? true)

  const saveMutation = useMutation({
    mutationFn: (body: SaveCompanyRequest) =>
      company ? api.put<Company>(`/api/admin/companies/${company.id}`, body) : api.post<Company>('/api/admin/companies', body),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'companies'] })
      onClose()
    },
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    saveMutation.mutate({ name: name.trim(), phone: phone.trim() || null, isActive })
  }

  return (
    <Modal
      open
      onClose={onClose}
      title={company ? 'Firmayı düzenle' : 'Firma ekle'}
      description={company ? `Kısa ad: ${company.slug}` : 'Kısa ad (slug) firma adından üretilir ve sonradan değişmez.'}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" form="company-form" className="btn btn-primary" disabled={saveMutation.isPending}>
            {saveMutation.isPending ? 'Kaydediliyor…' : 'Kaydet'}
          </button>
        </>
      }
    >
      <form id="company-form" onSubmit={submit} className="space-y-4">
        <Field label="Firma adı" htmlFor="company-name" hint="Kurgusal bir ad kullanın.">
          <input id="company-name" required maxLength={200} value={name} onChange={(e) => setName(e.target.value)} className="field-input" />
        </Field>
        <Field label="Telefon" htmlFor="company-phone">
          <input id="company-phone" type="tel" maxLength={32} value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="+90 850 000 00 00" className="field-input tabular" />
        </Field>
        <Switch label="Aktif (seferleri satışta)" checked={isActive} onChange={setIsActive} />
        {!company && (
          <p className="text-xs text-slate-500">Satışa başlamak için firmaya otobüs ve aktif bir tarife ekleyin.</p>
        )}
        {saveMutation.isError && (
          <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
            {mutationErrorMessage(saveMutation.error)}
          </p>
        )}
      </form>
    </Modal>
  )
}
