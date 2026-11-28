import { PlaceholderPage } from '../components/PlaceholderPage'

export function TripsPage() {
  return (
    <PlaceholderPage
      title="Seferler"
      description="Seferler tarihe göre listelenecek ve yeni sefer oluşturulabilecek."
      endpoints={['GET /api/admin/trips?date&companyId&page&pageSize', 'POST /api/admin/trips']}
      notes={[
        'Liste için trips.view yeterli; "Yeni sefer" düğmesi ve formu yalnızca trips.manage yetkisi olanlara gösterilmeli.',
        'Firma filtresi (companyId) yalnızca site yöneticisine gösterilmeli; firma kullanıcısı zaten yalnızca kendi firmasının seferlerini alır.',
      ]}
    />
  )
}
