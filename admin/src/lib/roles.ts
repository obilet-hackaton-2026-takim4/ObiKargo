/** Turkish names of the seeded roles. */
const ROLE_LABELS: Record<string, string> = {
  SiteAdmin: 'Site yöneticisi',
  CompanyAdmin: 'Firma yöneticisi',
  CompanyStaff: 'Gişe personeli',
}

const ROLE_CLASSES: Record<string, string> = {
  SiteAdmin: 'bg-violet-50 text-violet-800 ring-violet-200',
  CompanyAdmin: 'bg-brand-50 text-brand-800 ring-brand-200',
  CompanyStaff: 'bg-sky-50 text-sky-800 ring-sky-200',
}

export function roleLabel(role: string): string {
  return ROLE_LABELS[role] ?? role
}

export function roleClass(role: string): string {
  return ROLE_CLASSES[role] ?? 'bg-slate-100 text-slate-700 ring-slate-200'
}
