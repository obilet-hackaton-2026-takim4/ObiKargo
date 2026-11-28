import { PlaceholderPage } from '../components/PlaceholderPage'

export function CompaniesPage() {
  return (
    <PlaceholderPage
      title="Firmalar"
      description="Otobüs firmaları listelenecek ve yeni firma eklenebilecek."
      endpoints={['GET /api/admin/companies', 'POST /api/admin/companies']}
      notes={['Bu ekranı yalnızca site yöneticileri görür (menüde siteAdminOnly).']}
    />
  )
}
