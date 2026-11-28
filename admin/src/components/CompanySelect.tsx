import { useAuth } from '../auth/useAuth'
import { useCompanies } from '../lib/useCompanies'

interface CompanySelectProps {
  id: string
  value: string
  onChange: (value: string) => void
  /** Text of the empty option, e.g. "Tüm firmalar" or "Firma seçin". */
  emptyLabel: string
  required?: boolean
}

/** Company picker shown to site administrators only; renders nothing for company users. */
export function CompanySelect({ id, value, onChange, emptyLabel, required = false }: CompanySelectProps) {
  const { user } = useAuth()
  const companies = useCompanies()
  if (!user?.isSiteAdmin) return null

  return (
    <select
      id={id}
      value={value}
      required={required}
      onChange={(event) => onChange(event.target.value)}
      disabled={companies.isPending}
      className="field-input"
    >
      <option value="">{companies.isPending ? 'Firmalar yükleniyor…' : emptyLabel}</option>
      {(companies.data ?? []).map((company) => (
        <option key={company.id} value={company.id}>
          {company.name}
          {company.isActive ? '' : ' (pasif)'}
        </option>
      ))}
    </select>
  )
}
