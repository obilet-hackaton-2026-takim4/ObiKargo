import { Link, useParams } from 'react-router'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { PageHeader } from '../components/PageHeader'
import { PlaceholderCard } from '../components/PlaceholderPage'

export function ShipmentDetailPage() {
  const { orderId } = useParams()
  const { hasPermission } = useAuth()

  return (
    <>
      <PageHeader
        title={`Kargo #${orderId}`}
        actions={
          <Link to="/kargolar" className="text-sm font-medium text-indigo-700 hover:underline">
            ← Kargo Hareketleri
          </Link>
        }
      />

      <div className="space-y-6">
        <PlaceholderCard
          description="Kargonun detayları gösterilecek ve kargonun durumu güncellenebilecek."
          endpoints={['GET /api/admin/shipments/{orderId}', 'POST /api/admin/shipments/{orderId}/status']}
        />

        {/* Rendered only for users who may enter measurements; others never see this section. */}
        {hasPermission(Permissions.ShipmentsMeasure) && (
          <PlaceholderCard
            heading="Ölçüm gir"
            description="Kargonun ölçülen gerçek ağırlığı (kg) ve desisi girilecek; dönen fiyat farkına göre ek ücret veya iade bilgisi gösterilecek."
            endpoints={['POST /api/admin/shipments/{orderId}/measure']}
            notes={['İstek ve yanıt tipleri hazır: MeasureRequest, MeasureResponse (src/api/types.ts).']}
          />
        )}
      </div>
    </>
  )
}
