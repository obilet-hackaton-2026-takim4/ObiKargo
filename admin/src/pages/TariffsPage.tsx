import { PlaceholderPage } from '../components/PlaceholderPage'

export function TariffsPage() {
  return (
    <PlaceholderPage
      title="Tarifeler"
      description="Kargo fiyat tarifeleri listelenecek, yeni tarife eklenecek ve mevcut tarifeler güncellenebilecek."
      endpoints={['GET /api/admin/tariffs', 'POST /api/admin/tariffs', 'PUT /api/admin/tariffs/{id}']}
    />
  )
}
