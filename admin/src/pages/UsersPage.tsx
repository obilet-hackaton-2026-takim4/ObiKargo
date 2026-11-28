import { PlaceholderPage } from '../components/PlaceholderPage'

export function UsersPage() {
  return (
    <PlaceholderPage
      title="Kullanıcılar"
      description="Panel kullanıcıları listelenecek ve rol seçilerek yeni kullanıcı eklenebilecek."
      endpoints={['GET /api/admin/users', 'POST /api/admin/users', 'GET /api/admin/roles']}
    />
  )
}
