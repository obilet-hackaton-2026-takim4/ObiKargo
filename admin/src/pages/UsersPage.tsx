import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus, ShieldCheck, Users } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { api, getErrorMessage } from '../api/client'
import type { AdminUser, CreateAdminUserRequest, Role, SetUserActiveRequest } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { CompanySelect } from '../components/CompanySelect'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { SectionCard } from '../components/SectionCard'
import { EmptyState } from '../components/ui/EmptyState'
import { Field } from '../components/ui/Field'
import { Modal } from '../components/ui/Modal'
import { SkeletonRows } from '../components/ui/Skeleton'
import { Switch } from '../components/ui/Switch'
import { initials } from '../layout/initials'
import { mutationErrorMessage } from '../lib/errors'
import { roleClass, roleLabel } from '../lib/roles'
import { useCompanies } from '../lib/useCompanies'

const PERMISSION_LABELS: Record<string, string> = {
  'trips.view': 'Seferleri görür',
  'trips.manage': 'Sefer ekler',
  'buses.manage': 'Otobüs yönetir',
  'tariffs.manage': 'Tarife yönetir',
  'shipments.view': 'Kargoları görür',
  'shipments.measure': 'Kargo kabul ve ölçüm',
  'reports.view': 'Raporları görür',
  'companies.manage': 'Firma yönetir',
  'users.manage': 'Kullanıcı yönetir',
  'tickets.view': 'Talepleri görür',
  'tickets.manage': 'Talepleri yanıtlar',
}

export function UsersPage() {
  const { user } = useAuth()
  const isSiteAdmin = user?.isSiteAdmin === true
  const queryClient = useQueryClient()
  const [companyId, setCompanyId] = useState('')
  const [creating, setCreating] = useState(false)

  const usersQuery = useQuery({
    queryKey: ['admin', 'users', isSiteAdmin ? companyId : 'own'],
    queryFn: ({ signal }) => api.get<AdminUser[]>('/api/admin/users', { query: { companyId }, signal }),
  })
  const rolesQuery = useQuery({
    queryKey: ['admin', 'roles'],
    queryFn: ({ signal }) => api.get<Role[]>('/api/admin/roles', { signal }),
    staleTime: Infinity,
  })

  const toggleMutation = useMutation({
    mutationFn: ({ id, isActive }: { id: number; isActive: boolean }) =>
      api.put<AdminUser>(`/api/admin/users/${id}/active`, { isActive } satisfies SetUserActiveRequest),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['admin', 'users'] }),
  })

  const users = usersQuery.data ?? []
  const columns = isSiteAdmin ? 5 : 4

  return (
    <>
      <PageHeader
        title="Kullanıcılar"
        description={isSiteAdmin ? 'Panel kullanıcıları ve rolleri.' : `${user?.companyName ?? 'Firmanızın'} panel kullanıcıları.`}
        actions={
          <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
            <Plus className="size-4" aria-hidden="true" /> Kullanıcı ekle
          </button>
        }
      />

      <div className="grid gap-6 xl:grid-cols-3">
        <div className="space-y-4 xl:col-span-2">
          {isSiteAdmin && (
            <div className="w-full sm:w-64">
              <CompanySelect id="user-company" value={companyId} onChange={setCompanyId} emptyLabel="Tüm kullanıcılar" />
            </div>
          )}
          {toggleMutation.isError && (
            <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
              {getErrorMessage(toggleMutation.error)}
            </p>
          )}
          {usersQuery.isError ? (
            <ErrorNotice message={getErrorMessage(usersQuery.error)} onRetry={() => void usersQuery.refetch()} />
          ) : (
            <div className="card overflow-hidden">
              <div className="overflow-x-auto">
                <table className="table-base">
                  <thead>
                    <tr>
                      <th scope="col">Kullanıcı</th>
                      {isSiteAdmin && <th scope="col">Firma</th>}
                      <th scope="col">Rol</th>
                      <th scope="col">Durum</th>
                      <th scope="col">
                        <span className="sr-only">Aktiflik</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {usersQuery.isPending ? (
                      <SkeletonRows columns={columns} />
                    ) : users.length === 0 ? (
                      <tr>
                        <td colSpan={columns}>
                          <EmptyState icon={Users} title="Kullanıcı yok" />
                        </td>
                      </tr>
                    ) : (
                      users.map((row) => (
                        <tr key={row.id}>
                          <td>
                            <div className="flex items-center gap-3">
                              <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-slate-100 text-xs font-semibold text-slate-700">
                                {initials(row.fullName)}
                              </span>
                              <div className="min-w-0">
                                <p className="font-medium text-slate-900">
                                  {row.fullName}
                                  {row.id === user?.id && <span className="ml-1.5 text-xs font-normal text-slate-400">(siz)</span>}
                                </p>
                                <p className="truncate text-xs text-slate-500">{row.email}</p>
                              </div>
                            </div>
                          </td>
                          {isSiteAdmin && <td className="whitespace-nowrap">{row.companyName ?? <span className="text-slate-400">Site geneli</span>}</td>}
                          <td>
                            <div className="flex flex-wrap gap-1">
                              {row.roles.map((role) => (
                                <Badge key={role} className={roleClass(role)} dot={false}>
                                  {roleLabel(role)}
                                </Badge>
                              ))}
                            </div>
                          </td>
                          <td>
                            <Badge
                              className={row.isActive ? 'bg-emerald-50 text-emerald-800 ring-emerald-200' : 'bg-slate-100 text-slate-600 ring-slate-200'}
                            >
                              {row.isActive ? 'Aktif' : 'Pasif'}
                            </Badge>
                          </td>
                          <td className="text-right">
                            <Switch
                              hideLabel
                              label={`${row.fullName} aktif`}
                              checked={row.isActive}
                              disabled={row.id === user?.id || toggleMutation.isPending}
                              onChange={(isActive) => toggleMutation.mutate({ id: row.id, isActive })}
                            />
                          </td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>

        <SectionCard title="Roller" description="Her rolün açtığı yetkiler.">
          <ul className="space-y-4">
            {(rolesQuery.data ?? []).map((role) => (
              <li key={role.id}>
                <div className="flex items-center gap-2">
                  <ShieldCheck className="size-4 text-brand-700" aria-hidden="true" />
                  <p className="text-sm font-semibold text-slate-900">{roleLabel(role.name)}</p>
                  {role.isSiteLevel && <span className="text-xs text-slate-400">site geneli</span>}
                </div>
                <div className="mt-2 flex flex-wrap gap-1">
                  {role.permissions.map((permission) => (
                    <span key={permission} className="rounded-md bg-slate-100 px-1.5 py-0.5 text-[11px] text-slate-600">
                      {PERMISSION_LABELS[permission] ?? permission}
                    </span>
                  ))}
                </div>
              </li>
            ))}
          </ul>
        </SectionCard>
      </div>

      {creating && <CreateUserModal roles={rolesQuery.data ?? []} onClose={() => setCreating(false)} />}
    </>
  )
}

function CreateUserModal({ roles, onClose }: { roles: Role[]; onClose: () => void }) {
  const { user } = useAuth()
  const isSiteAdmin = user?.isSiteAdmin === true
  const queryClient = useQueryClient()
  const companies = useCompanies()
  const [fullName, setFullName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  // Site admins pick a company ('' = site-level user); company admins always add to their own company.
  const [companyId, setCompanyId] = useState('')
  const isSiteLevelUser = isSiteAdmin && companyId === ''
  const allowedRoles = roles.filter((role) => role.isSiteLevel === isSiteLevelUser)
  const [roleName, setRoleName] = useState('')
  const effectiveRole = allowedRoles.some((r) => r.name === roleName) ? roleName : (allowedRoles[allowedRoles.length - 1]?.name ?? '')

  const createMutation = useMutation({
    mutationFn: (body: CreateAdminUserRequest) => api.post<AdminUser>('/api/admin/users', body),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['admin', 'users'] })
      onClose()
    },
  })

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    createMutation.mutate({
      fullName: fullName.trim(),
      email: email.trim(),
      password,
      companyId: isSiteAdmin && companyId ? Number(companyId) : null,
      roles: [effectiveRole],
    })
  }

  return (
    <Modal
      open
      onClose={onClose}
      title="Kullanıcı ekle"
      description={isSiteAdmin ? undefined : `${user?.companyName ?? 'Firmanıza'} eklenecek.`}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" form="user-form" className="btn btn-primary" disabled={createMutation.isPending || !effectiveRole}>
            {createMutation.isPending ? 'Kaydediliyor…' : 'Kullanıcıyı ekle'}
          </button>
        </>
      }
    >
      <form id="user-form" onSubmit={submit} className="space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Ad soyad" htmlFor="user-name">
            <input id="user-name" required maxLength={200} value={fullName} onChange={(e) => setFullName(e.target.value)} className="field-input" />
          </Field>
          <Field label="E-posta" htmlFor="user-email">
            <input id="user-email" type="email" required maxLength={200} value={email} onChange={(e) => setEmail(e.target.value)} className="field-input" />
          </Field>
        </div>
        <Field label="Geçici parola" htmlFor="user-password" hint="En az 8 karakter. Kullanıcıya güvenli bir yoldan iletin.">
          <input
            id="user-password"
            type="text"
            required
            minLength={8}
            maxLength={200}
            autoComplete="new-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="field-input font-mono"
          />
        </Field>
        <div className="grid gap-4 sm:grid-cols-2">
          {isSiteAdmin && (
            <Field label="Firma" htmlFor="user-form-company">
              <select id="user-form-company" value={companyId} onChange={(e) => setCompanyId(e.target.value)} className="field-input">
                <option value="">Site geneli (firmasız)</option>
                {(companies.data ?? []).map((company) => (
                  <option key={company.id} value={company.id}>
                    {company.name}
                  </option>
                ))}
              </select>
            </Field>
          )}
          <Field label="Rol" htmlFor="user-role">
            <select id="user-role" required value={effectiveRole} onChange={(e) => setRoleName(e.target.value)} className="field-input">
              {allowedRoles.map((role) => (
                <option key={role.id} value={role.name}>
                  {roleLabel(role.name)}
                </option>
              ))}
            </select>
          </Field>
        </div>
        {createMutation.isError && (
          <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
            {mutationErrorMessage(createMutation.error)}
          </p>
        )}
      </form>
    </Modal>
  )
}
