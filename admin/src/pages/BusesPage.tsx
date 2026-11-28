import { PlaceholderPage } from '../components/PlaceholderPage'

export function BusesPage() {
  return (
    <PlaceholderPage
      title="Otobüsler"
      description="Firmanın otobüsleri listelenecek ve otobüs modeli seçilerek yeni otobüs eklenebilecek."
      endpoints={['GET /api/admin/buses', 'POST /api/admin/buses', 'GET /api/admin/bus-models']}
    />
  )
}
