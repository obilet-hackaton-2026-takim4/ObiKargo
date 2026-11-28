import { PlaceholderPage } from '../components/PlaceholderPage'

export function ReportsPage() {
  return (
    <PlaceholderPage
      title="Raporlar"
      description="Seçilen tarih aralığı için günlük satış raporu gösterilecek: sipariş adedi, ciro, taşınan kg ve desi, ek ücretler ve iadeler."
      endpoints={['GET /api/admin/reports/daily?from&to&companyId']}
      notes={[
        'Firma filtresi (companyId) yalnızca site yöneticisine gösterilmeli.',
        'Satır tipi hazır: DailyReportRow (src/api/types.ts).',
      ]}
    />
  )
}
