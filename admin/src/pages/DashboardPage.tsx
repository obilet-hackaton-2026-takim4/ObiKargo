import { PlaceholderPage } from '../components/PlaceholderPage'

export function DashboardPage() {
  return (
    <PlaceholderPage
      title="Panel"
      description="Günün özeti burada gösterilecek: bugünkü seferler, kargo adedi ve günlük ciro kartları."
      endpoints={[
        'GET /api/admin/reports/daily?from&to&companyId',
        'GET /api/admin/trips?date&companyId&page&pageSize',
      ]}
      notes={[
        'Bu sayfayı giriş yapan herkes görür; her kart yalnızca ilgili yetki varsa gösterilmeli (reports.view, trips.view).',
      ]}
    />
  )
}
