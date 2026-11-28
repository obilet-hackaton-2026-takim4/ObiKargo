import { PlaceholderPage } from '../components/PlaceholderPage'

export function TicketsPage() {
  return (
    <PlaceholderPage
      title="Destek Talepleri"
      description="Destek talepleri duruma göre listelenecek; talebin durumu güncellenip çözüm notu yazılabilecek."
      endpoints={['GET /api/admin/tickets?status&page&pageSize', 'PUT /api/admin/tickets/{id}']}
      notes={[
        'Liste için tickets.view yeterli; durum güncelleme ve çözüm notu yalnızca tickets.manage yetkisi olanlara gösterilmeli.',
        'Güncelleme isteğinin tipi hazır: UpdateTicketRequest (src/api/types.ts).',
      ]}
    />
  )
}
