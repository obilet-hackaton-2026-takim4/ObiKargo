import { PlaceholderPage } from '../components/PlaceholderPage'

export function ShipmentsPage() {
  return (
    <PlaceholderPage
      title="Kargo Hareketleri"
      description="Kargolar durum, takip numarası ve tarihe göre filtrelenerek listelenecek; satıra tıklanınca kargo detayına gidilecek."
      endpoints={['GET /api/admin/shipments?status&trackingNumber&date&page&pageSize']}
      notes={['Detay sayfasının rotası hazır: /kargolar/:orderId (ShipmentDetailPage).']}
    />
  )
}
